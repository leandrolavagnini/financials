using System.Text.Json.Serialization;

namespace Financials.Application.Imports;

[JsonConverter(typeof(JsonStringEnumConverter<StatementFormat>))]
public enum StatementFormat
{
    Pdf,
    Csv,
    Ofx
}

public enum ImportFailure
{
    UnsupportedFile,
    FileTooLarge,
    UnreadableFile,
    AiNotConfigured,
    ProviderError
}

public sealed class StatementImportException(ImportFailure failure, string? detail = null)
    : Exception(detail ?? "The statement could not be imported.")
{
    public ImportFailure Failure { get; } = failure;
}

public sealed record CategoryOption(Guid Id, string Name);

public sealed record StatementEntry(
    DateOnly Date,
    string Description,
    decimal Value,
    bool IsExpense,
    string? Reason,
    Guid? CategoryId);

public sealed record StatementContent(IReadOnlyList<StatementEntry> Entries, int Omitted);
