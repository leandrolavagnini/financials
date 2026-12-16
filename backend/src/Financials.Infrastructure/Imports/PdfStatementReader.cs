using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Financials.Application.Ai;
using Financials.Application.Imports;

namespace Financials.Infrastructure.Imports;

public sealed class PdfStatementReader(IAiGateway gateway)
{
    public const string NotExpenseReason = "Não é gasto";

    private const int MaxOutputTokens = 16000;

    private static readonly JsonObject Nullable = new() { ["type"] = new JsonArray("integer", "null") };

    private static readonly AiJsonSchema Schema = new(
        "statement_entries",
        new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["periodEndYear"] = Nullable.DeepClone(),
                ["periodEndMonth"] = Nullable.DeepClone(),
                ["entries"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject
                        {
                            ["day"] = new JsonObject { ["type"] = "integer" },
                            ["month"] = new JsonObject { ["type"] = "integer" },
                            ["year"] = Nullable.DeepClone(),
                            ["description"] = new JsonObject { ["type"] = "string" },
                            ["amount"] = new JsonObject { ["type"] = "number" },
                            ["isExpense"] = new JsonObject { ["type"] = "boolean" },
                            ["reason"] = new JsonObject { ["type"] = "string" },
                            ["categoryId"] = new JsonObject { ["type"] = "string" }
                        },
                        ["required"] = new JsonArray(
                            "day",
                            "month",
                            "year",
                            "description",
                            "amount",
                            "isExpense",
                            "reason",
                            "categoryId"),
                        ["additionalProperties"] = false
                    }
                }
            },
            ["required"] = new JsonArray("periodEndYear", "periodEndMonth", "entries"),
            ["additionalProperties"] = false
        });

    private const string Instructions = """
        You read a credit card invoice or a bank statement and list every individual transaction in it.
        Rules:
        - One item per transaction line. Never include totals, subtotals, balances, limits, interest summaries or payment summaries as transactions.
        - day, month and year are the date of the transaction. When the document prints only day and month, set year to null.
        - periodEndYear and periodEndMonth are the year and month in which the statement period ends (the invoice closing or statement end date); null if unknown.
        - amount is always a positive number in the document currency.
        - isExpense is true when the transaction is money spent by the account holder (purchases, fees, debits).
        - isExpense is false for money received, refunds, reversals, salary, transfers received and payments of the credit card invoice itself; give a short reason in the document language, otherwise an empty string.
        - categoryId must be exactly one of the ids in the category list you are given. Use the id of the closest category; when none is clearly right use the id of the category named "Outros" if present; use an empty string for items that are not expenses.
        - description is the merchant or text printed for the transaction, without the date or amount.
        """;

    public async Task<StatementContent> ReadAsync(
        byte[] pdf,
        IReadOnlyList<CategoryOption> categories,
        CancellationToken cancellationToken)
    {
        var list = new StringBuilder("Categories (id: name):\n");

        foreach (var category in categories)
        {
            list.Append(category.Id).Append(": ").AppendLine(category.Name);
        }

        var prompt = new AiPrompt(
            Instructions,
            list.ToString(),
            MaxOutputTokens,
            new AiDocument(pdf, "application/pdf"),
            Schema);
        var reply = await gateway.CompleteAsync(prompt, cancellationToken);
        return Parse(reply, categories);
    }

    public static StatementContent Parse(string reply, IReadOnlyList<CategoryOption> categories)
    {
        JsonNode? root;

        try
        {
            root = JsonNode.Parse(reply);
        }
        catch (JsonException)
        {
            throw new StatementImportException(ImportFailure.ProviderError);
        }

        if (root is not JsonObject { } document || document["entries"] is not JsonArray items)
        {
            throw new StatementImportException(ImportFailure.ProviderError);
        }

        var known = categories.Select(category => category.Id).ToHashSet();
        var periodEnd = (Year: Number(document["periodEndYear"]), Month: Number(document["periodEndMonth"]));
        var entries = new List<StatementEntry>();
        var omitted = 0;

        foreach (var item in items)
        {
            var entry = ReadEntry(item, periodEnd, known);

            if (entry is null)
            {
                omitted++;
            }
            else
            {
                entries.Add(entry);
            }
        }

        if (entries.Count == 0)
        {
            throw new StatementImportException(ImportFailure.UnreadableFile);
        }

        return new StatementContent(entries, omitted);
    }

    private static StatementEntry? ReadEntry(JsonNode? item, (int? Year, int? Month) periodEnd, HashSet<Guid> known)
    {
        var day = Number(item?["day"]);
        var month = Number(item?["month"]);
        var year = Number(item?["year"]) ?? InferYear(month, periodEnd);
        var amount = Decimal(item?["amount"]);

        if (day is null || month is null || year is null || amount is null or 0
            || year is < 1990 or > 2100 || month is < 1 or > 12
            || day < 1 || day > DateTime.DaysInMonth(year.Value, month.Value))
        {
            return null;
        }

        var description = StatementText.Clean(Text(item?["description"]));
        var expense = item?["isExpense"]?.GetValueKind() == JsonValueKind.True;
        var reason = StatementText.Clean(Text(item?["reason"]));
        var categoryId = Guid.TryParse(Text(item?["categoryId"]), out var parsed) && known.Contains(parsed)
            ? parsed
            : (Guid?)null;

        return new StatementEntry(
            new DateOnly(year.Value, month.Value, day.Value),
            description.Length == 0 ? StatementText.UnnamedEntry : description,
            Math.Abs(amount.Value),
            expense,
            expense ? null : reason.Length == 0 ? NotExpenseReason : reason,
            expense ? categoryId : null);
    }

    private static int? InferYear(int? month, (int? Year, int? Month) periodEnd)
    {
        if (month is null || periodEnd.Year is null || periodEnd.Month is null)
        {
            return null;
        }

        return month > periodEnd.Month ? periodEnd.Year - 1 : periodEnd.Year;
    }

    private static int? Number(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<double>(out var number) && number == Math.Floor(number)
            ? (int)number
            : null;

    private static decimal? Decimal(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<decimal>(out var number) ? number : null;

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
