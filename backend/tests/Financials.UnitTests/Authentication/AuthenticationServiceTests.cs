using Financials.Application.Abstractions;
using Financials.Application.Authentication;
using Financials.Infrastructure.Authentication;
using Financials.Infrastructure.Households;
using Financials.Infrastructure.Identity;
using Financials.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace Financials.UnitTests.Authentication;

public sealed class AuthenticationServiceTests : IDisposable
{
    private const string Email = "user@example.test";
    private const string Password = "Valid-Passw0rd!";

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly FakeTimeProvider timeProvider = new(DateTimeOffset.UtcNow);
    private readonly ServiceProvider provider;
    private readonly IServiceScope scope;

    public AuthenticationServiceTests()
    {
        connection.Open();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(timeProvider);
        services.AddSingleton(Options.Create(new JwtOptions
        {
            SigningKey = new string('k', JwtOptions.MinimumSigningKeyLength),
            Issuer = "tests",
            Audience = "tests"
        }));
        services.AddSingleton<ICurrentGroup>(new CurrentGroup());
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        services.AddScoped<IAuthenticationService, AuthenticationService>();

        provider = services.BuildServiceProvider();
        scope = provider.CreateScope();
        Context.Database.EnsureCreated();
    }

    private IAuthenticationService Service => scope.ServiceProvider.GetRequiredService<IAuthenticationService>();

    private ApplicationDbContext Context => scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    private static CancellationToken Token => CancellationToken.None;

    [Fact]
    public async Task Should_CreateUser_When_RegistrationIsValid()
    {
        var result = await Service.RegisterAsync(Email, Password, Token);

        result.Status.ShouldBe(RegistrationStatus.Created);
        result.User!.Email.ShouldBe(Email);
    }

    [Fact]
    public async Task Should_ReportConflict_When_EmailIsAlreadyUsed()
    {
        await Service.RegisterAsync(Email, Password, Token);

        var result = await Service.RegisterAsync(Email.ToUpperInvariant(), Password, Token);

        result.Status.ShouldBe(RegistrationStatus.EmailAlreadyUsed);
        (await Context.Users.CountAsync(Token)).ShouldBe(1);
    }

    [Fact]
    public async Task Should_ReportPasswordErrors_When_PasswordIsWeak()
    {
        var result = await Service.RegisterAsync(Email, "weak", Token);

        result.Status.ShouldBe(RegistrationStatus.Invalid);
        result.Errors!.ShouldContainKey("password");
    }

    [Fact]
    public async Task Should_IssueTokens_When_CredentialsAreCorrect()
    {
        await Service.RegisterAsync(Email, Password, Token);

        var tokens = await Service.LoginAsync(Email, Password, Token);

        tokens.ShouldNotBeNull();
        tokens.AccessToken.ShouldNotBeNullOrWhiteSpace();
        tokens.AccessTokenExpiresAt.ShouldBe(timeProvider.GetUtcNow().AddMinutes(15));
        (await Context.RefreshTokens.SingleAsync(Token)).TokenHash.ShouldNotBe(tokens.RefreshToken);
    }

    [Theory]
    [InlineData(Email, "Wrong-Passw0rd!")]
    [InlineData("unknown@example.test", Password)]
    public async Task Should_Reject_When_CredentialsAreIncorrect(string email, string password)
    {
        await Service.RegisterAsync(Email, Password, Token);

        (await Service.LoginAsync(email, password, Token)).ShouldBeNull();
    }

    [Fact]
    public async Task Should_LockAccount_When_PasswordFailsFiveTimes()
    {
        await Service.RegisterAsync(Email, Password, Token);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await Service.LoginAsync(Email, "Wrong-Passw0rd!", Token);
        }

        (await Service.LoginAsync(Email, Password, Token)).ShouldBeNull();
        var user = await Context.Users.SingleAsync(Token);
        user.LockoutEnd.ShouldNotBeNull();
        user.LockoutEnd.Value.ShouldBeInRange(
            DateTimeOffset.UtcNow.AddMinutes(14),
            DateTimeOffset.UtcNow.AddMinutes(16));
    }

    [Fact]
    public async Task Should_RotateToken_When_RefreshTokenIsValid()
    {
        var first = await RegisterAndLoginAsync();

        var second = await Service.RefreshAsync(first.RefreshToken, Token);

        second.ShouldNotBeNull();
        second.RefreshToken.ShouldNotBe(first.RefreshToken);
        (await Service.RefreshAsync(first.RefreshToken, Token)).ShouldBeNull();
        (await Service.RefreshAsync(second.RefreshToken, Token)).ShouldNotBeNull();
    }

    [Fact]
    public async Task Should_Reject_When_RefreshTokenIsExpired()
    {
        var tokens = await RegisterAndLoginAsync();

        timeProvider.Advance(TimeSpan.FromDays(8));

        (await Service.RefreshAsync(tokens.RefreshToken, Token)).ShouldBeNull();
    }

    [Fact]
    public async Task Should_RevokeToken_When_OwnerLogsOut()
    {
        var tokens = await RegisterAndLoginAsync();
        var userId = (await Context.Users.SingleAsync(Token)).Id;

        await Service.LogoutAsync(userId, tokens.RefreshToken, Token);

        (await Service.RefreshAsync(tokens.RefreshToken, Token)).ShouldBeNull();
    }

    [Fact]
    public async Task Should_KeepToken_When_AnotherUserLogsOutWithIt()
    {
        var tokens = await RegisterAndLoginAsync();

        await Service.LogoutAsync(Guid.NewGuid(), tokens.RefreshToken, Token);

        (await Service.RefreshAsync(tokens.RefreshToken, Token)).ShouldNotBeNull();
    }

    public void Dispose()
    {
        scope.Dispose();
        provider.Dispose();
        connection.Dispose();
    }

    private async Task<AuthTokens> RegisterAndLoginAsync()
    {
        await Service.RegisterAsync(Email, Password, Token);
        return (await Service.LoginAsync(Email, Password, Token))!;
    }
}
