using System.Globalization;
using System.Text.RegularExpressions;
using Financials.Application.Imports;

namespace Financials.Infrastructure.Imports;

public static partial class OfxStatementReader
{
    public const string IncomeReason = "Entrada de dinheiro";

    public static StatementContent Read(byte[] content)
    {
        var text = Decode(content);
        var blocks = Transaction().Matches(text);

        if (blocks.Count == 0)
        {
            throw new StatementImportException(ImportFailure.UnreadableFile);
        }

        var entries = new List<StatementEntry>();
        var omitted = 0;

        foreach (var block in blocks.Select(match => match.Groups["body"].Value))
        {
            var entry = ReadEntry(block);

            if (entry is null)
            {
                omitted++;
            }
            else
            {
                entries.Add(entry);
            }
        }

        return new StatementContent(entries, omitted);
    }

    private static StatementEntry? ReadEntry(string block)
    {
        if (!TryDate(Field(block, "DTPOSTED"), out var date)
            || !StatementText.TryParseAmount(Field(block, "TRNAMT"), null, out var amount)
            || amount == 0)
        {
            return null;
        }

        var name = StatementText.Clean(Field(block, "NAME"));
        var memo = StatementText.Clean(Field(block, "MEMO"));
        var description = Describe(name, memo);
        var expense = amount < 0;
        return new StatementEntry(date, description, Math.Abs(amount), expense, expense ? null : IncomeReason, null);
    }

    private static string Describe(string name, string memo)
    {
        if (name.Length == 0 && memo.Length == 0)
        {
            return StatementText.UnnamedEntry;
        }

        if (name.Length == 0 || name.Equals(memo, StringComparison.OrdinalIgnoreCase))
        {
            return memo;
        }

        return memo.Length == 0 ? name : StatementText.Clean($"{name} - {memo}");
    }

    private static string? Field(string block, string tag)
    {
        var match = Regex.Match(block, $@"<{tag}>\s*([^<\r\n]*)", RegexOptions.IgnoreCase);
        return match.Success ? System.Net.WebUtility.HtmlDecode(match.Groups[1].Value.Trim()) : null;
    }

    private static bool TryDate(string? value, out DateOnly date)
    {
        date = default;
        var digits = value is null ? string.Empty : new string(value.TakeWhile(char.IsAsciiDigit).ToArray());
        return digits.Length >= 8
            && DateOnly.TryParseExact(digits[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    private static string Decode(byte[] content)
    {
        var header = System.Text.Encoding.Latin1.GetString(content, 0, Math.Min(content.Length, 600));
        return Regex.IsMatch(header, @"CHARSET:\s*(1252|8859-?1)", RegexOptions.IgnoreCase)
            ? System.Text.Encoding.Latin1.GetString(content)
            : StatementText.Decode(content);
    }

    [GeneratedRegex(@"<STMTTRN>(?<body>.*?)(?:</STMTTRN>|(?=<STMTTRN>)|(?=</BANKTRANLIST>)|(?=</CCSTMTTRNRS>)|$)", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Transaction();
}
