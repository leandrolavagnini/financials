using Financials.Api.Authentication;
using Financials.Application.Abstractions;
using Financials.Application.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Financials.Api.Endpoints;

public static class AuthenticationEndpoints
{
    public static void MapAuthentication(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Authentication");

        group.MapPost("/register", RegisterAsync)
            .WithName("Register")
            .WithSummary("Creates a user account")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/login", LoginAsync)
            .WithName("Login")
            .WithSummary("Issues tokens for valid credentials")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost("/refresh", RefreshAsync)
            .WithName("RefreshSession")
            .WithSummary("Exchanges the refresh token cookie for new tokens")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost("/logout", LogoutAsync)
            .RequireAuthorization()
            .WithName("Logout")
            .WithSummary("Revokes the refresh token and removes its cookie")
            .ProducesProblem(StatusCodes.Status401Unauthorized);
    }

    private static async Task<Results<Created<RegisteredUser>, ValidationProblem, ProblemHttpResult>> RegisterAsync(
        RegisterRequest request,
        IAuthenticationService service,
        CancellationToken cancellationToken)
    {
        var result = await service.RegisterAsync(request.Email, request.Password, cancellationToken);

        return result.Status switch
        {
            RegistrationStatus.Created => TypedResults.Created((string?)null, result.User),
            RegistrationStatus.EmailAlreadyUsed => TypedResults.Problem(
                "The email is already in use.",
                statusCode: StatusCodes.Status409Conflict),
            _ => TypedResults.ValidationProblem(result.Errors!)
        };
    }

    private static async Task<Results<Ok<AccessTokenResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request,
        HttpResponse response,
        RefreshCookie cookie,
        IAuthenticationService service,
        CancellationToken cancellationToken)
    {
        var tokens = await service.LoginAsync(request.Email, request.Password, cancellationToken);

        return tokens is null ? Unauthorized("Invalid credentials.") : Issue(tokens, response, cookie);
    }

    private static async Task<Results<Ok<AccessTokenResponse>, ProblemHttpResult>> RefreshAsync(
        HttpRequest request,
        HttpResponse response,
        RefreshCookie cookie,
        IAuthenticationService service,
        CancellationToken cancellationToken)
    {
        var tokens = cookie.Read(request) is { Length: > 0 } refreshToken
            ? await service.RefreshAsync(refreshToken, cancellationToken)
            : null;

        return tokens is null ? Unauthorized("Invalid refresh token.") : Issue(tokens, response, cookie);
    }

    private static async Task<Results<NoContent, UnauthorizedHttpResult>> LogoutAsync(
        HttpRequest request,
        HttpResponse response,
        RefreshCookie cookie,
        ICurrentUser currentUser,
        IAuthenticationService service,
        CancellationToken cancellationToken)
    {
        if (currentUser.Id is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        if (cookie.Read(request) is { Length: > 0 } refreshToken)
        {
            await service.LogoutAsync(userId, refreshToken, cancellationToken);
        }

        cookie.Delete(response);
        return TypedResults.NoContent();
    }

    private static Ok<AccessTokenResponse> Issue(AuthTokens tokens, HttpResponse response, RefreshCookie cookie)
    {
        cookie.Append(response, tokens.RefreshToken);
        return TypedResults.Ok(new AccessTokenResponse(tokens.AccessToken, tokens.AccessTokenExpiresAt));
    }

    private static ProblemHttpResult Unauthorized(string detail) =>
        TypedResults.Problem(detail, statusCode: StatusCodes.Status401Unauthorized);
}
