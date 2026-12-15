using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Financials.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Financials.UnitTests.Endpoints;

public sealed class AuthenticationEndpointsTests : IDisposable
{
    private const string Email = "user@example.test";
    private const string Password = "Valid-Passw0rd!";

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly List<IDisposable> disposables = [];

    public AuthenticationEndpointsTests() => connection.Open();

    [Fact]
    public async Task Should_SendProtectedCookie_When_CredentialsAreCorrect()
    {
        using var client = await CreateClientAsync();

        var response = await LoginAsync(client, Password);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cookie = SetCookie(response).ToLowerInvariant();
        cookie.ShouldStartWith("refresh_token=");
        cookie.ShouldContain("; httponly");
        cookie.ShouldContain("; samesite=strict");
        cookie.ShouldContain("; secure");
        cookie.ShouldContain("; path=/api/auth");
        cookie.ShouldContain("; max-age=604800");
        var body = await ReadBodyAsync(response);
        body.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["accessToken", "accessTokenExpiresAt"]);
    }

    [Fact]
    public async Task Should_OmitSecureFlag_When_ConfigurationDisablesIt()
    {
        using var client = await CreateClientAsync(secureCookie: false);

        var response = await LoginAsync(client, Password);

        SetCookie(response).ToLowerInvariant().ShouldNotContain("secure");
    }

    [Fact]
    public async Task Should_AnswerWithSameMessage_When_CredentialsAreIncorrect()
    {
        using var client = await CreateClientAsync();

        var wrongPassword = await LoginAsync(client, "Wrong-Passw0rd!");
        var unknownEmail = await LoginAsync(client, Password, "unknown@example.test");

        wrongPassword.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unknownEmail.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        wrongPassword.Headers.Contains("Set-Cookie").ShouldBeFalse();
        (await ReadBodyAsync(wrongPassword)).GetProperty("detail").GetString()
            .ShouldBe((await ReadBodyAsync(unknownEmail)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Should_ReplaceCookie_When_RefreshTokenIsValid()
    {
        using var client = await CreateClientAsync();
        var first = CookiePair(await LoginAsync(client, Password));

        var response = await PostAsync(client, "/api/auth/refresh", first);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        CookiePair(response).ShouldNotBe(first);
        (await ReadBodyAsync(response)).TryGetProperty("refreshToken", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Reject_When_RefreshTokenWasAlreadyUsed()
    {
        using var client = await CreateClientAsync();
        var first = CookiePair(await LoginAsync(client, Password));
        await PostAsync(client, "/api/auth/refresh", first);

        var response = await PostAsync(client, "/api/auth/refresh", first);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Should_Reject_When_CookieIsMissing()
    {
        using var client = await CreateClientAsync();

        var response = await PostAsync(client, "/api/auth/refresh");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Should_RevokeTokenAndDeleteCookie_When_UserLogsOut()
    {
        using var client = await CreateClientAsync();
        var login = await LoginAsync(client, Password);
        var cookie = CookiePair(login);
        var accessToken = (await ReadBodyAsync(login)).GetProperty("accessToken").GetString();

        var response = await PostAsync(client, "/api/auth/logout", cookie, accessToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var deleted = SetCookie(response).ToLowerInvariant();
        deleted.ShouldStartWith("refresh_token=;");
        deleted.ShouldContain("expires=thu, 01 jan 1970");
        deleted.ShouldContain("; path=/api/auth");
        (await PostAsync(client, "/api/auth/refresh", cookie)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Should_Reject_When_LogoutHasNoAccessToken()
    {
        using var client = await CreateClientAsync();
        var cookie = CookiePair(await LoginAsync(client, Password));

        var response = await PostAsync(client, "/api/auth/logout", cookie);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await PostAsync(client, "/api/auth/refresh", cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    public void Dispose()
    {
        disposables.ForEach(disposable => disposable.Dispose());
        connection.Dispose();
    }

    private async Task<HttpClient> CreateClientAsync(bool secureCookie = true)
    {
        var root = new WebApplicationFactory<Program>();
        var factory = root.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:Database", "Host=unused");
            builder.UseSetting("Jwt:SigningKey", new string('k', 32));
            builder.UseSetting("Logs:File:Enabled", "false");
            builder.UseSetting("Logs:Console:Enabled", "false");
            builder.UseSetting("Auth:RefreshCookie:Secure", secureCookie.ToString());
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
                services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
            });
        });
        disposables.Add(factory);
        disposables.Add(root);

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreatedAsync();
        }

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var registration = await client.PostAsJsonAsync("/api/auth/register", new { email = Email, password = Password });
        registration.StatusCode.ShouldBe(HttpStatusCode.Created);

        return client;
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string password, string email = Email) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password });

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string path,
        string? cookie = null,
        string? accessToken = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);

        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return client.SendAsync(request);
    }

    private static string SetCookie(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie").Single();

    private static string CookiePair(HttpResponseMessage response) => SetCookie(response).Split(';')[0];

    private static Task<JsonElement> ReadBodyAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>();
}
