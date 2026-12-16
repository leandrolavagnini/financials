using System.Text.Json.Serialization;

namespace Financials.Application.Imports;

[JsonConverter(typeof(JsonStringEnumConverter<PreviewStatus>))]
public enum PreviewStatus
{
    New,
    NotExpense,
    Duplicate
}

public sealed record PreviewEntry(
    DateOnly Date,
    string Description,
    decimal Value,
    Guid? CategoryId,
    PreviewStatus Status,
    string? Reason);

public sealed record StatementPreview(StatementFormat Format, IReadOnlyList<PreviewEntry> Entries, int Omitted);

public sealed record ConfirmedEntry(DateOnly Date, string Description, decimal Value, Guid CategoryId);

public enum ConfirmStatus
{
    Success,
    InvalidCategory
}

public sealed record ConfirmOutcome(ConfirmStatus Status, int Created = 0, int? EntryIndex = null);

public interface IStatementImportService
{
    Task<StatementPreview> AnalyzeAsync(string fileName, byte[] content, CancellationToken cancellationToken);

    Task<ConfirmOutcome> ConfirmAsync(IReadOnlyList<ConfirmedEntry> entries, CancellationToken cancellationToken);
}
