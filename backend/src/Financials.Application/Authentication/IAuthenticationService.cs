namespace Financials.Application.Authentication;

public interface IAuthenticationService
{
    Task<RegistrationResult> RegisterAsync(string email, string password, CancellationToken cancellationToken);

    Task<AuthTokens?> LoginAsync(string email, string password, CancellationToken cancellationToken);

    Task<AuthTokens?> RefreshAsync(string refreshToken, CancellationToken cancellationToken);

    Task LogoutAsync(Guid userId, string refreshToken, CancellationToken cancellationToken);
}
