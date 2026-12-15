using System.ComponentModel.DataAnnotations;

namespace Financials.Api.Endpoints;

public sealed record RegisterRequest
{
    [Required, EmailAddress, MaxLength(256)]
    public required string Email { get; init; }

    [Required, MaxLength(128)]
    public required string Password { get; init; }
}

public sealed record LoginRequest
{
    [Required, MaxLength(256)]
    public required string Email { get; init; }

    [Required, MaxLength(128)]
    public required string Password { get; init; }
}

public sealed record AccessTokenResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt);
