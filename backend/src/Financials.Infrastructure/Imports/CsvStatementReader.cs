using System.Globalization;
using System.Text;
using Financials.Application.Imports;

namespace Financials.Infrastructure.Imports;

public sealed record CsvTable(char Delimiter, IReadOnlyList<string[]> Rows);

public sealed record CsvMapping(
    int FirstDataRow,
    int DateColumn,
    int DescriptionColumn,
    int ValueColumn,
    bool ExpensesAreNegative,
    string DateOrder,
    char DecimalSeparator);

public static class CsvStatementReader
{
    public const string IncomeReason = "Entrada de dinheiro";

    public const string RefundReason = "Estorno ou pagamento";

    private static readonly char[] Delimiters = [';', ',', '\t', '|'];

    public static CsvTable Parse(byte[] content)
    {
        var text = StatementText.Decode(content);
        var delimiter = DetectDelimiter(text);
        var rows = Split(text, delimiter).Where(row => row.Any(cell => cell.Trim().Length > 0)).ToList();

        if (rows.Count < 2)
        {
            throw new StatementImportException(ImportFailure.UnreadableFile);
        }

        return new CsvTable(delimiter, rows);
    }

    public static StatementContent Read(CsvTable table, CsvMapping mapping)
    {
        var entries = new List<StatementEntry>();
        var omitted = 0;
        var widest = Math.Max(mapping.DateColumn, Math.Max(mapping.DescriptionColumn, mapping.ValueColumn));

        foreach (var row in table.Rows.Skip(mapping.FirstDataRow))
        {
            if (row.Length <= widest
                || !TryDate(row[mapping.DateColumn], mapping.DateOrder, out var date)
                || !StatementText.TryParseAmount(row[mapping.ValueColumn], mapping.DecimalSeparator, out var amount)
                || amount == 0)
            {
                omitted++;
                continue;
            }

            var description = StatementText.Clean(row[mapping.DescriptionColumn]);
            var expense = mapping.ExpensesAreNegative ? amount < 0 : amount > 0;
            var reason = expense ? null : mapping.ExpensesAreNegative ? IncomeReason : RefundReason;
            entries.Add(new StatementEntry(
                date,
                description.Length == 0 ? StatementText.UnnamedEntry : description,
                Math.Abs(amount),
                expense,
                reason,
                null));
        }

        if (entries.Count == 0)
        {
            throw new StatementImportException(ImportFailure.UnreadableFile);
        }

        return new StatementContent(entries, omitted);
    }

    public static bool TryDate(string? text, string order, out DateOnly date)
    {
        date = default;
        var parts = (text ?? string.Empty).Trim()
            .Split([' ', 'T'], 2, StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()?
            .Split(['/', '-', '.'], StringSplitOptions.RemoveEmptyEntries);

        if (parts is not { Length: 3 } || !parts.All(part => part.All(char.IsAsciiDigit)))
        {
            return false;
        }

        var numbers = parts.Select(part => int.Parse(part, CultureInfo.InvariantCulture)).ToArray();
        var iso = parts[0].Length == 4;
        var (year, month, day) = iso ? (numbers[0], numbers[1], numbers[2])
            : order switch
            {
                "MDY" => (numbers[2], numbers[0], numbers[1]),
                "YMD" => (numbers[0], numbers[1], numbers[2]),
                _ => (numbers[2], numbers[1], numbers[0])
            };

        if (year < 100)
        {
            year += 2000;
        }

        if (year is < 1900 or > 2200 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
        {
            return false;
        }

        date = new DateOnly(year, month, day);
        return true;
    }

    private static char DetectDelimiter(string text)
    {
        var lines = text.Split('\n').Where(line => line.Trim().Length > 0).Take(12).ToList();
        var best = ';';
        var bestScore = 0;

        foreach (var candidate in Delimiters)
        {
            var counts = lines.Select(line => Split(line, candidate).FirstOrDefault()?.Length - 1 ?? 0)
                .Where(count => count > 0)
                .ToList();

            if (counts.Count == 0)
            {
                continue;
            }

            var mode = counts.GroupBy(count => count).OrderByDescending(group => group.Count()).ThenByDescending(group => group.Key).First();
            var score = mode.Key * mode.Count();

            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }

    private static IEnumerable<string[]> Split(string text, char delimiter)
    {
        var row = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];

            if (quoted)
            {
                if (character == '"' && index + 1 < text.Length && text[index + 1] == '"')
                {
                    cell.Append('"');
                    index++;
                }
                else if (character == '"')
                {
                    quoted = false;
                }
                else
                {
                    cell.Append(character);
                }
            }
            else if (character == '"')
            {
                quoted = true;
            }
            else if (character == delimiter)
            {
                row.Add(cell.ToString());
                cell.Clear();
            }
            else if (character is '\r' or '\n')
            {
                if (character == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
                {
                    index++;
                }

                row.Add(cell.ToString());
                cell.Clear();
                yield return row.ToArray();
                row.Clear();
            }
            else
            {
                cell.Append(character);
            }
        }

        if (cell.Length > 0 || row.Count > 0)
        {
            row.Add(cell.ToString());
            yield return row.ToArray();
        }
    }
}
