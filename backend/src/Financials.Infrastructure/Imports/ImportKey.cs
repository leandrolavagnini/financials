using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Financials.Application.Imports;

namespace Financials.Infrastructure.Imports;

public static class ImportKey
{
    public static string Compute(DateOnly date, decimal value, string description)
    {
        var text = string.Create(
            CultureInfo.InvariantCulture,
            $"{date:yyyy-MM-dd}|{Math.Abs(value):0.00}|{Normalize(description)}");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    public static string Normalize(string description)
    {
        var decomposed = description.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(character));
            }
        }

        return string.Join(' ', builder.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    public static IReadOnlyList<PreviewEntry> Mark(
        IReadOnlyList<StatementEntry> entries,
        IReadOnlyDictionary<string, int> existing)
    {
        var seen = new Dictionary<string, int>();
        var preview = new List<PreviewEntry>(entries.Count);

        foreach (var entry in entries)
        {
            if (!entry.IsExpense)
            {
                preview.Add(new PreviewEntry(
                    entry.Date,
                    entry.Description,
                    entry.Value,
                    null,
                    PreviewStatus.NotExpense,
                    entry.Reason));
                continue;
            }

            var key = Compute(entry.Date, entry.Value, entry.Description);
            seen[key] = seen.GetValueOrDefault(key) + 1;
            var duplicate = existing.GetValueOrDefault(key) >= seen[key];
            preview.Add(new PreviewEntry(
                entry.Date,
                entry.Description,
                entry.Value,
                entry.CategoryId,
                duplicate ? PreviewStatus.Duplicate : PreviewStatus.New,
                null));
        }

        return preview;
    }
}
