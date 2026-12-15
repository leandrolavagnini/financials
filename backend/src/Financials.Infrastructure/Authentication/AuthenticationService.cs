using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Financials.Application.Authentication;
using Financials.Domain.Budgets;
using Financials.Domain.Households;
using Financials.Infrastructure.Identity;
using Financials.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace Financials.Infrastructure.Authentication;

public sealed class AuthenticationService(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext context,
    IOptions<JwtOptions> options,
    TimeProvider timeProvider) : IAuthenticationService
{
    private readonly JwtOptions jwtOptions = options.Value;

    public async Task<RegistrationResult> RegisterAsync(string email, string password, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return new RegistrationResult(RegistrationStatus.EmailAlreadyUsed);
        }

        var group = new HouseholdGroup();
        var user = new ApplicationUser { UserName = email, Email = email, GroupId = group.Id };
        var groupEntry = context.HouseholdGroups.Add(group);
        var categoryEntries = ExpenseCategory.CreateDefaults(group.Id)
            .Select(category => context.ExpenseCategories.Add(category))
            .ToList();
        IdentityResult result;

        try
        {
            result = await userManager.CreateAsync(user, password);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return new RegistrationResult(RegistrationStatus.EmailAlreadyUsed);
        }

        if (result.Succeeded)
        {
            return new RegistrationResult(RegistrationStatus.Created, new RegisteredUser(user.Id, email));
        }

        if (result.Errors.Any(error => error.Code is nameof(IdentityErrorDescriber.DuplicateEmail)
                or nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            return new RegistrationResult(RegistrationStatus.EmailAlreadyUsed);
        }

        categoryEntries.ForEach(entry => entry.State = EntityState.Detached);
        groupEntry.State = EntityState.Detached;

        var errors = result.Errors
            .GroupBy(error => error.Code.StartsWith("Password", StringComparison.Ordinal) ? "password" : "email")
            .ToDictionary(group => group.Key, group => group.Select(error => error.Description).ToArray());

        return new RegistrationResult(RegistrationStatus.Invalid, Errors: errors);
    }

    public async Task<AuthTokens?> LoginAsync(string email, string password, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByEmailAsync(email);

        if (user is null || await userManager.IsLockedOutAsync(user))
        {
            return null;
        }

        if (!await userManager.CheckPasswordAsync(user, password))
        {
            await userManager.AccessFailedAsync(user);
            return null;
        }

        if (user.AccessFailedCount > 0)
        {
            await userManager.ResetAccessFailedCountAsync(user);
        }

        var tokens = await IssueTokensAsync(user);
        await context.SaveChangesAsync(cancellationToken);
        return tokens;
    }

    public async Task<AuthTokens?> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var tokenHash = Hash(refreshToken);
        var storedToken = await context.RefreshTokens
            .SingleOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);
        var now = timeProvider.GetUtcNow();

        if (storedToken is null || !storedToken.IsActive(now))
        {
            return null;
        }

        var user = await userManager.FindByIdAsync(storedToken.UserId.ToString());

        if (user is null)
        {
            return null;
        }

        storedToken.Revoke(now);
        var tokens = await IssueTokensAsync(user);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }

        return tokens;
    }

    public async Task LogoutAsync(Guid userId, string refreshToken, CancellationToken cancellationToken)
    {
        var tokenHash = Hash(refreshToken);
        var storedToken = await context.RefreshTokens.SingleOrDefaultAsync(
            token => token.TokenHash == tokenHash && token.UserId == userId,
            cancellationToken);

        if (storedToken is null)
        {
            return;
        }

        storedToken.Revoke(timeProvider.GetUtcNow());
        await context.SaveChangesAsync(cancellationToken);
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private async Task<AuthTokens> IssueTokensAsync(ApplicationUser user)
    {
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(jwtOptions.AccessTokenMinutes);
        var roles = await userManager.GetRolesAsync(user);
        var refreshToken = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwtOptions.Issuer,
            Audience = jwtOptions.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = user.Id.ToString(),
                [JwtRegisteredClaimNames.Email] = user.Email!,
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
                ["role"] = roles.ToArray()
            },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
                SecurityAlgorithms.HmacSha256)
        };

        context.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = Hash(refreshToken),
            ExpiresAt = now.AddDays(jwtOptions.RefreshTokenDays)
        });

        return new AuthTokens(new JsonWebTokenHandler().CreateToken(descriptor), expiresAt, refreshToken);
    }
}
