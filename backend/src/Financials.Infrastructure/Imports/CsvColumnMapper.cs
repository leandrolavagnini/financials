using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Financials.Application.Ai;
using Financials.Application.Imports;

namespace Financials.Infrastructure.Imports;

public sealed class CsvColumnMapper(IAiGateway gateway)
{
    public const int SampleRows = 8;

    private const int CellLimit = 60;

    private static readonly AiJsonSchema Schema = new(
        "csv_mapping",
        new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["firstDataRow"] = new JsonObject { ["type"] = "integer" },
                ["dateColumn"] = new JsonObject { ["type"] = "integer" },
                ["descriptionColumn"] = new JsonObject { ["type"] = "integer" },
                ["valueColumn"] = new JsonObject { ["type"] = "integer" },
                ["expensesAreNegative"] = new JsonObject { ["type"] = "boolean" },
                ["dateOrder"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("DMY", "MDY", "YMD") },
                ["decimalSeparator"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(".", ",") }
            },
            ["required"] = new JsonArray(
                "firstDataRow",
                "dateColumn",
                "descriptionColumn",
                "valueColumn",
                "expensesAreNegative",
                "dateOrder",
                "decimalSeparator"),
            ["additionalProperties"] = false
        });

    private const string Instructions = """
        You map the columns of a bank or credit card statement exported as CSV.
        You receive the first rows of the file, each prefixed by its zero-based row number and with cells separated by " | ".
        Identify: the zero-based number of the first row that holds a transaction (after any title or header rows),
        the zero-based column of the transaction date, of its description and of its amount,
        whether money spent appears as negative amounts (true) or as positive amounts (false),
        the order of the date parts (DMY, MDY or YMD) and the decimal separator of the amounts.
        If the file has separate debit and credit columns, use the debit column as the amount column.
        """;

    public async Task<CsvMapping> MapAsync(CsvTable table, CancellationToken cancellationToken)
    {
        var prompt = new AiPrompt(Instructions, Sample(table), 400, Schema: Schema);
        var reply = await gateway.CompleteAsync(prompt, cancellationToken);
        return Validate(reply, table);
    }

    private static string Sample(CsvTable table)
    {
        var builder = new StringBuilder();

        for (var index = 0; index < Math.Min(SampleRows, table.Rows.Count); index++)
        {
            var cells = table.Rows[index].Select(cell => cell.Length > CellLimit ? cell[..CellLimit] : cell);
            builder.Append(index).Append(": ").AppendLine(string.Join(" | ", cells));
        }

        return builder.ToString();
    }

    private static CsvMapping Validate(string reply, CsvTable table)
    {
        try
        {
            var node = JsonNode.Parse(reply)!;
            var mapping = new CsvMapping(
                node["firstDataRow"]!.GetValue<int>(),
                node["dateColumn"]!.GetValue<int>(),
                node["descriptionColumn"]!.GetValue<int>(),
                node["valueColumn"]!.GetValue<int>(),
                node["expensesAreNegative"]!.GetValue<bool>(),
                node["dateOrder"]!.GetValue<string>(),
                node["decimalSeparator"]!.GetValue<string>() == "," ? ',' : '.');
            var columns = new[] { mapping.DateColumn, mapping.DescriptionColumn, mapping.ValueColumn };
            var width = table.Rows.Skip(mapping.FirstDataRow).Select(row => row.Length).DefaultIfEmpty(0).Max();

            if (mapping.FirstDataRow < 0 || mapping.FirstDataRow >= table.Rows.Count
                || columns.Any(column => column < 0 || column >= width)
                || columns.Distinct().Count() != 3
                || mapping.DateOrder is not ("DMY" or "MDY" or "YMD"))
            {
                throw new StatementImportException(ImportFailure.UnreadableFile);
            }

            return mapping;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or NullReferenceException or FormatException)
        {
            throw new StatementImportException(ImportFailure.UnreadableFile);
        }
    }
}
