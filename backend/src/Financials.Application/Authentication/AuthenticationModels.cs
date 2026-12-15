namespace Financials.Application.Authentication;

public sealed record AuthTokens(string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken);

public sealed record RegisteredUser(Guid Id, string Email);

public enum RegistrationStatus
{
    Created,
    EmailAlreadyUsed,
    Invalid
}

public sealed record RegistrationResult(
    RegistrationStatus Status,
    RegisteredUser? User = null,
    IReadOnlyDictionary<string, string[]>? Errors = null);
