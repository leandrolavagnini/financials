using Financials.Application.Households;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Financials.Api.Endpoints;

public static class HouseholdEndpoints
{
    public static void MapHousehold(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/group")
            .WithTags("Household group")
            .RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapGet("/members", GetMembersAsync)
            .WithName("GetGroupMembers")
            .WithSummary("Lists the members of the current group");

        group.MapPost("/members", AddMemberAsync)
            .WithName("AddGroupMember")
            .WithSummary("Moves an existing account into the current group")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<Ok<IReadOnlyList<HouseholdMember>>> GetMembersAsync(
        IHouseholdService service,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetMembersAsync(cancellationToken));

    private static async Task<Results<Created<HouseholdMember>, ProblemHttpResult>> AddMemberAsync(
        AddMemberRequest request,
        IHouseholdService service,
        CancellationToken cancellationToken)
    {
        var result = await service.AddMemberAsync(request.Email, cancellationToken);

        return result.Status switch
        {
            AddMemberStatus.Added => TypedResults.Created((string?)null, result.Member),
            AddMemberStatus.UnknownEmail => TypedResults.Problem(
                "There is no account with this email.",
                statusCode: StatusCodes.Status404NotFound),
            _ => TypedResults.Problem(
                "This account is already a member of the group.",
                statusCode: StatusCodes.Status409Conflict)
        };
    }
}
