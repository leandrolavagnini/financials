using Financials.Application.Ai;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Financials.Api.Endpoints;

public static class AiSettingsEndpoints
{
    public static void MapAiSettings(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ai-settings")
            .WithTags("AI settings")
            .RequireAuthorization()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapGet("/", async (IAiSettingsService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetAsync(cancellationToken)))
            .WithName("GetAiSettings")
            .WithSummary("Returns the AI provider settings of the group, never the API key");

        group.MapPut("/", async Task<Results<Ok<AiSettingsView>, ProblemHttpResult>> (AiSettingsRequest request, IAiSettingsService service, CancellationToken cancellationToken) =>
            {
                var result = await service.SaveAsync(Data(request), cancellationToken);
                return result.Status == AiSettingsStatus.Success ? TypedResults.Ok(result.Value!) : MissingKey();
            })
            .WithName("SaveAiSettings")
            .WithSummary("Saves the provider, model and API key; a blank key keeps the saved one");

        group.MapDelete("/", async (IAiSettingsService service, CancellationToken cancellationToken) =>
            {
                await service.DeleteAsync(cancellationToken);
                return TypedResults.NoContent();
            })
            .WithName("DeleteAiSettings")
            .WithSummary("Removes the AI settings and the stored API key");

        group.MapPost("/test", async Task<Results<Ok<AiTestOutcome>, ProblemHttpResult>> (AiSettingsRequest request, IAiSettingsService service, CancellationToken cancellationToken) =>
            {
                var result = await service.TestAsync(Data(request), cancellationToken);
                return result.Status == AiSettingsStatus.Success ? TypedResults.Ok(result.Value!) : MissingKey();
            })
            .WithName("TestAiSettings")
            .WithSummary("Tests a provider, model and key without saving them");
    }

    private static AiSettingsData Data(AiSettingsRequest request) =>
        new(request.Provider, request.Model, request.ApiKey);

    private static ProblemHttpResult MissingKey() =>
        TypedResults.Problem("An API key is required.", statusCode: StatusCodes.Status422UnprocessableEntity);
}
