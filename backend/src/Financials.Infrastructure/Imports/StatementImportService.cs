using System.Diagnostics;
using System.Text;
using Financials.Application.Ai;
using Financials.Application.Imports;
using Financials.Domain.Budgets;
using Financials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Financials.Infrastructure.Imports;

public sealed class StatementImportService(
    ApplicationDbContext context,
    IAiGateway gateway,
    CsvColumnMapper csvMapper,
    PdfStatementReader pdfReader,
    StatementClassifier classifier,
    ILogger<StatementImportService> logger) : IStatementImportService
{
    public const int MaxBytes = 10 * 1024 * 1024;

    public const int MaxEntries = 1000;

    public async Task<StatementPreview> AnalyzeAsync(string fileName, byte[] content, CancellationToken cancellationToken)
    {
        var format = DetectFormat(fileName) ?? throw new StatementImportException(ImportFailure.UnsupportedFile);

        if (content.Length > MaxBytes)
        {
            throw new StatementImportException(ImportFailure.FileTooLarge);
        }

        if (content.Length == 0 || format == StatementFormat.Pdf && !LooksLikeReadablePdf(content))
        {
            throw new StatementImportException(ImportFailure.UnreadableFile);
        }

        if (!await gateway.IsConfiguredAsync(cancellationToken))
        {
            throw new StatementImportException(ImportFailure.AiNotConfigured);
        }

        var clock = Stopwatch.StartNew();

        try
        {
            var categories = await ActiveCategoriesAsync(cancellationToken);
            var parsed = await ReadAsync(format, content, categories, cancellationToken);

            if (parsed.Entries.Count > MaxEntries)
            {
                throw new StatementImportException(ImportFailure.FileTooLarge, "The file has too many entries.");
            }

            var entries = format == StatementFormat.Pdf
                ? WithFallbackCategory(parsed.Entries, categories)
                : await classifier.ClassifyAsync(parsed.Entries, categories, cancellationToken);
            var existing = await ExistingCountsAsync(entries, cancellationToken);
            var preview = new StatementPreview(format, ImportKey.Mark(entries, existing), parsed.Omitted);
            logger.LogInformation(
                "Statement analyzed: {Format}, {SizeBytes} bytes, {Entries} entries, {Omitted} omitted, {ElapsedMs} ms",
                format,
                content.Length,
                preview.Entries.Count,
                preview.Omitted,
                clock.ElapsedMilliseconds);
            return preview;
        }
        catch (AiNotConfiguredException)
        {
            throw new StatementImportException(ImportFailure.AiNotConfigured);
        }
        catch (AiProviderException exception)
        {
            logger.LogWarning(
                "Statement analysis failed at the AI provider: {Format}, {SizeBytes} bytes, {Failure}, {ElapsedMs} ms",
                format,
                content.Length,
                exception.Failure,
                clock.ElapsedMilliseconds);
            throw new StatementImportException(ImportFailure.ProviderError);
        }
        catch (StatementImportException exception)
        {
            logger.LogWarning(
                "Statement analysis failed: {Format}, {SizeBytes} bytes, {Failure}, {ElapsedMs} ms",
                format,
                content.Length,
                exception.Failure,
                clock.ElapsedMilliseconds);
            throw;
        }
    }

    public async Task<ConfirmOutcome> ConfirmAsync(IReadOnlyList<ConfirmedEntry> entries, CancellationToken cancellationToken)
    {
        var active = (await ActiveCategoriesAsync(cancellationToken)).Select(category => category.Id).ToHashSet();

        for (var index = 0; index < entries.Count; index++)
        {
            if (!active.Contains(entries[index].CategoryId))
            {
                return new ConfirmOutcome(ConfirmStatus.InvalidCategory, EntryIndex: index);
            }
        }

        context.VariableExpenses.AddRange(entries.Select(entry =>
        {
            var description = StatementText.Clean(entry.Description);
            return new VariableExpense
            {
                Description = description,
                Value = entry.Value,
                Date = entry.Date,
                CategoryId = entry.CategoryId,
                Source = ExpenseSource.Import,
                ImportKey = ImportKey.Compute(entry.Date, entry.Value, description)
            };
        }));
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Statement confirmed: {Created} expenses created", entries.Count);
        return new ConfirmOutcome(ConfirmStatus.Success, entries.Count);
    }

    private static StatementFormat? DetectFormat(string fileName) =>
        Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".pdf" => StatementFormat.Pdf,
            ".csv" => StatementFormat.Csv,
            ".ofx" => StatementFormat.Ofx,
            _ => null
        };

    private static bool LooksLikeReadablePdf(byte[] content) =>
        content.AsSpan(0, Math.Min(content.Length, 1024)).IndexOf("%PDF-"u8) >= 0
        && content.AsSpan().IndexOf("/Encrypt"u8) < 0;

    private async Task<StatementContent> ReadAsync(
        StatementFormat format,
        byte[] content,
        IReadOnlyList<CategoryOption> categories,
        CancellationToken cancellationToken)
    {
        switch (format)
        {
            case StatementFormat.Ofx:
                return OfxStatementReader.Read(content);
            case StatementFormat.Csv:
                var table = CsvStatementReader.Parse(content);
                return CsvStatementReader.Read(table, await csvMapper.MapAsync(table, cancellationToken));
            default:
                return await pdfReader.ReadAsync(content, categories, cancellationToken);
        }
    }

    private static IReadOnlyList<StatementEntry> WithFallbackCategory(
        IReadOnlyList<StatementEntry> entries,
        IReadOnlyList<CategoryOption> categories)
    {
        var fallback = StatementClassifier.FallbackCategory(categories);
        return entries.Select(entry => entry.IsExpense && entry.CategoryId is null
            ? entry with { CategoryId = fallback }
            : entry).ToList();
    }

    private async Task<IReadOnlyList<CategoryOption>> ActiveCategoriesAsync(CancellationToken cancellationToken) =>
        await context.ExpenseCategories
            .AsNoTracking()
            .Where(category => category.IsActive)
            .OrderBy(category => category.Name)
            .Select(category => new CategoryOption(category.Id, category.Name))
            .ToListAsync(cancellationToken);

    private async Task<Dictionary<string, int>> ExistingCountsAsync(
        IReadOnlyList<StatementEntry> entries,
        CancellationToken cancellationToken)
    {
        var keys = entries.Where(entry => entry.IsExpense)
            .Select(entry => ImportKey.Compute(entry.Date, entry.Value, entry.Description))
            .Distinct()
            .ToList();

        if (keys.Count == 0)
        {
            return [];
        }

        var counts = await context.VariableExpenses
            .AsNoTracking()
            .Where(expense => expense.ImportKey != null && keys.Contains(expense.ImportKey))
            .GroupBy(expense => expense.ImportKey!)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        return counts.ToDictionary(item => item.Key, item => item.Count);
    }
}
