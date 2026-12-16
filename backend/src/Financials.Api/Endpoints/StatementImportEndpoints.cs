using Financials.Application.Imports;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Financials.Api.Endpoints;

public static class StatementImportEndpoints
{
    private const int MaxBytes = 10 * 1024 * 1024;

    private const long RequestLimit = MaxBytes + 1024 * 1024;

    public static void MapStatementImports(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/statement-imports")
            .WithTags("Statement imports")
            .RequireAuthorization()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost("/analyze", async Task<Results<Ok<StatementPreview>, ProblemHttpResult>> (IFormFile file, IStatementImportService service, CancellationToken cancellationToken) =>
            {
                try
                {
                    if (file.Length > MaxBytes)
                    {
                        throw new StatementImportException(ImportFailure.FileTooLarge);
                    }

                    await using var stream = file.OpenReadStream();
                    using var buffer = new MemoryStream((int)file.Length);
                    await stream.CopyToAsync(buffer, cancellationToken);
                    return TypedResults.Ok(await service.AnalyzeAsync(file.FileName, buffer.ToArray(), cancellationToken));
                }
                catch (StatementImportException exception)
                {
                    return Problem(exception.Failure);
                }
            })
            .DisableAntiforgery()
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(RequestLimit))
            .WithName("AnalyzeStatement")
            .WithSummary("Reads a PDF, CSV or OFX statement and returns a preview; nothing is saved");

        group.MapPost("/", async Task<Results<Ok<ConfirmImportResponse>, ProblemHttpResult>> (ConfirmImportRequest request, IStatementImportService service, CancellationToken cancellationToken) =>
            {
                var entries = request.Entries
                    .Select(entry => new ConfirmedEntry(entry.Date, entry.Description, entry.Value, entry.CategoryId))
                    .ToList();
                var outcome = await service.ConfirmAsync(entries, cancellationToken);
                return outcome.Status == ConfirmStatus.Success
                    ? TypedResults.Ok(new ConfirmImportResponse(outcome.Created))
                    : TypedResults.Problem(
                        "The category of an entry is not available.",
                        statusCode: StatusCodes.Status422UnprocessableEntity,
                        extensions: new Dictionary<string, object?> { ["entryIndex"] = outcome.EntryIndex });
            })
            .WithName("ConfirmStatementImport")
            .WithSummary("Creates one variable expense for each reviewed entry, all or nothing");
    }

    private static ProblemHttpResult Problem(ImportFailure failure)
    {
        var (status, code, detail) = failure switch
        {
            ImportFailure.UnsupportedFile => (StatusCodes.Status415UnsupportedMediaType, "unsupported-file", "Send a PDF, CSV or OFX file."),
            ImportFailure.FileTooLarge => (StatusCodes.Status413PayloadTooLarge, "file-too-large", "The file is too large."),
            ImportFailure.UnreadableFile => (StatusCodes.Status422UnprocessableEntity, "unreadable-file", "The file could not be read."),
            ImportFailure.AiNotConfigured => (StatusCodes.Status409Conflict, "ai-not-configured", "Configure the AI provider first."),
            _ => (StatusCodes.Status502BadGateway, "provider-error", "The AI provider could not process the file.")
        };

        return TypedResults.Problem(
            detail,
            statusCode: status,
            extensions: new Dictionary<string, object?> { ["code"] = code });
    }
}
