using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Financials.Domain.Budgets;

namespace Financials.Infrastructure.Imports;

public static partial class StatementText
{
    public const string UnnamedEntry = "Sem descrição";

    public static string Decode(byte[] content)
    {
        var offset = content.Length >= 3 && content[0] == 0xEF && content[1] == 0xBB && content[2] == 0xBF ? 3 : 0;

        try
        {
            return new UTF8Encoding(false, true).GetString(content, offset, content.Length - offset);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(content, offset, content.Length - offset);
        }
    }

    public static string Clean(string? text)
    {
        var collapsed = WhiteSpace().Replace(text ?? string.Empty, " ").Trim();
        return collapsed.Length > VariableExpense.DescriptionMaxLength
            ? collapsed[..VariableExpense.DescriptionMaxLength].TrimEnd()
            : collapsed;
    }

    public static bool TryParseAmount(string? text, char? decimalSeparator, out decimal amount)
    {
        amount = 0;
        var raw = (text ?? string.Empty).Trim();

        if (raw.Length == 0)
        {
            return false;
        }

        var negative = raw.StartsWith('(') && raw.EndsWith(')') || raw.StartsWith('-') || raw.StartsWith('−')
            || raw.EndsWith('-');
        var digits = new StringBuilder();

        foreach (var character in raw)
        {
            if (char.IsAsciiDigit(character) || character is '.' or ',')
            {
                digits.Append(character);
            }
        }

        var number = digits.ToString().Trim('.', ',');

        if (number.Length == 0)
        {
            return false;
        }

        var separator = decimalSeparator ?? Guess(number);
        var other = separator == '.' ? ',' : '.';
        number = number.Replace(other.ToString(), string.Empty);

        if (number.Count(character => character == separator) > 1)
        {
            return false;
        }

        number = number.Replace(separator, '.');

        if (!decimal.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed))
        {
            return false;
        }

        amount = negative ? -parsed : parsed;
        return true;
    }

    private static char Guess(string number)
    {
        var comma = number.LastIndexOf(',');
        var dot = number.LastIndexOf('.');

        if (comma >= 0 && dot >= 0)
        {
            return comma > dot ? ',' : '.';
        }

        return comma >= 0 ? ',' : '.';
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}
