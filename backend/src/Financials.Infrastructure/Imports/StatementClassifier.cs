using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Financials.Application.Ai;
using Financials.Application.Imports;
using Financials.Domain.Budgets;

namespace Financials.Infrastructure.Imports;

public sealed class StatementClassifier(IAiGateway gateway)
{
    public const int BatchSize = 100;

    private const int MaxOutputTokens = 8000;

    private static readonly AiJsonSchema Schema = new(
        "classification",
        new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["items"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject
                        {
                            ["index"] = new JsonObject { ["type"] = "integer" },
                            ["categoryId"] = new JsonObject { ["type"] = "string" },
                            ["isExpense"] = new JsonObject { ["type"] = "boolean" },
                            ["reason"] = new JsonObject { ["type"] = "string" }
                        },
                        ["required"] = new JsonArray("index", "categoryId", "isExpense", "reason"),
                        ["additionalProperties"] = false
                    }
                }
            },
            ["required"] = new JsonArray("items"),
            ["additionalProperties"] = false
        });

    private const string Instructions = """
        You classify the transactions of a bank or credit card statement. You receive a category list (id: name) and numbered transaction descriptions.
        For each description return its index, the id of the best category from the list, whether it is an expense and a short reason.
        - isExpense is true for money spent by the account holder: purchases, fees, bills, debits.
        - isExpense is false for payments of the credit card invoice itself, transfers between the holder's own accounts, refunds, reversals and money received; then give a short reason in the language of the description, otherwise an empty string.
        - categoryId must be exactly one id from the list. When no category clearly fits, use the id of the category named "Outros".
        """;

    public static Guid? FallbackCategory(IReadOnlyList<CategoryOption> categories) =>
        categories.FirstOrDefault(category => ExpenseCategory.Normalize(category.Name) == ExpenseCategory.Normalize("Outros"))?.Id
        ?? categories.OrderBy(category => category.Name, StringComparer.CurrentCultureIgnoreCase).FirstOrDefault()?.Id;

    public async Task<IReadOnlyList<StatementEntry>> ClassifyAsync(
        IReadOnlyList<StatementEntry> entries,
        IReadOnlyList<CategoryOption> categories,
        CancellationToken cancellationToken)
    {
        var fallback = FallbackCategory(categories);
        var known = categories.Select(category => category.Id).ToHashSet();
        var result = entries.ToList();
        var pending = Enumerable.Range(0, entries.Count).Where(index => entries[index].IsExpense).ToList();

        foreach (var batch in pending.Chunk(BatchSize))
        {
            var answers = await AskAsync(batch.Select(index => entries[index].Description).ToList(), categories, cancellationToken);

            for (var position = 0; position < batch.Length; position++)
            {
                var entry = entries[batch[position]];
                answers.TryGetValue(position, out var answer);
                var category = answer.CategoryId is { } id && known.Contains(id) ? id : fallback;
                result[batch[position]] = answer.IsExpense == false
                    ? entry with { IsExpense = false, Reason = answer.Reason ?? PdfStatementReader.NotExpenseReason, CategoryId = null }
                    : entry with { CategoryId = category };
            }
        }

        return result;
    }

    private async Task<Dictionary<int, (Guid? CategoryId, bool? IsExpense, string? Reason)>> AskAsync(
        IReadOnlyList<string> descriptions,
        IReadOnlyList<CategoryOption> categories,
        CancellationToken cancellationToken)
    {
        var text = new StringBuilder("Categories (id: name):\n");

        foreach (var category in categories)
        {
            text.Append(category.Id).Append(": ").AppendLine(category.Name);
        }

        text.AppendLine().AppendLine("Transactions (index: description):");

        for (var index = 0; index < descriptions.Count; index++)
        {
            text.Append(index).Append(": ").AppendLine(descriptions[index]);
        }

        var reply = await gateway.CompleteAsync(
            new AiPrompt(Instructions, text.ToString(), MaxOutputTokens, Schema: Schema),
            cancellationToken);
        var answers = new Dictionary<int, (Guid?, bool?, string?)>();

        try
        {
            if (JsonNode.Parse(reply) is not JsonObject { } root || root["items"] is not JsonArray items)
            {
                throw new StatementImportException(ImportFailure.ProviderError);
            }

            foreach (var item in items)
            {
                if (item?["index"] is JsonValue { } indexValue && indexValue.TryGetValue<int>(out var index))
                {
                    var category = Guid.TryParse(Text(item["categoryId"]), out var id) ? id : (Guid?)null;
                    var expense = item["isExpense"] is JsonValue { } flag && flag.TryGetValue<bool>(out var value) ? value : (bool?)null;
                    var reason = StatementText.Clean(Text(item["reason"]));
                    answers[index] = (category, expense, reason.Length == 0 ? null : reason);
                }
            }
        }
        catch (JsonException)
        {
            throw new StatementImportException(ImportFailure.ProviderError);
        }

        return answers;
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
