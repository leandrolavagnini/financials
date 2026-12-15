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

namespace Financials.UnitTests.Households;

public sealed class HouseholdEndpointsTests : IDisposable
{
    private const string Ana = "ana@example.test";
    private const string Bia = "bia@example.test";
    private const string Password = "Valid-Passw0rd!";

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly WebApplicationFactory<Program> root = new();
    private readonly WebApplicationFactory<Program> factory;

    public HouseholdEndpointsTests()
    {
        connection.Open();
        factory = root.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:Database", "Host=unused");
            builder.UseSetting("Jwt:SigningKey", new string('k', 32));
            builder.UseSetting("Logs:File:Enabled", "false");
            builder.UseSetting("Logs:Console:Enabled", "false");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
                services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
            });
        });
        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
    }

    [Fact]
    public async Task Should_BeAloneInNewGroup_When_AccountIsCreated()
    {
        using var ana = await SignUpAsync(Ana);
        await RegisterAsync(Bia);

        (await MemberEmailsAsync(ana)).ShouldBe([Ana]);
    }

    [Fact]
    public async Task Should_NotLeaveOrphanGroup_When_RegistrationFails()
    {
        await RegisterAsync(Ana);
        using var client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/auth/register", new { email = Bia, password = "weak" });
        await client.PostAsJsonAsync("/api/auth/register", new { email = Ana, password = Password });

        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await context.HouseholdGroups.CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task Should_MoveAccountImmediately_When_MemberAddsItsEmail()
    {
        using var ana = await SignUpAsync(Ana);
        using var bia = await SignUpAsync(Bia);

        var response = await AddAsync(ana, Bia.ToUpperInvariant());

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await MemberEmailsAsync(ana)).ShouldBe([Ana, Bia]);
        (await MemberEmailsAsync(bia)).ShouldBe([Ana, Bia]);
    }

    [Theory]
    [InlineData("unknown@example.test", HttpStatusCode.NotFound)]
    [InlineData(Ana, HttpStatusCode.Conflict)]
    [InlineData("not-an-email", HttpStatusCode.BadRequest)]
    public async Task Should_KeepGroup_When_EmailCannotBeAdded(string email, HttpStatusCode expected)
    {
        using var ana = await SignUpAsync(Ana);

        var response = await AddAsync(ana, email);

        response.StatusCode.ShouldBe(expected);
        (await MemberEmailsAsync(ana)).ShouldBe([Ana]);
    }

    [Fact]
    public async Task Should_Reject_When_NotAuthenticated()
    {
        using var client = factory.CreateClient();

        (await client.GetAsync("/api/group/members")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await AddAsync(client, Ana)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    public void Dispose()
    {
        factory.Dispose();
        root.Dispose();
        connection.Dispose();
    }

    private async Task RegisterAsync(string email)
    {
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new { email, password = Password });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private async Task<HttpClient> SignUpAsync(string email)
    {
        await RegisterAsync(email);
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        return client;
    }

    private static Task<HttpResponseMessage> AddAsync(HttpClient client, string email) =>
        client.PostAsJsonAsync("/api/group/members", new { email });

    private static async Task<IEnumerable<string?>> MemberEmailsAsync(HttpClient client)
    {
        var body = await client.GetFromJsonAsync<JsonElement>("/api/group/members");
        return body.EnumerateArray().Select(member => member.GetProperty("email").GetString()).ToArray();
    }
}
