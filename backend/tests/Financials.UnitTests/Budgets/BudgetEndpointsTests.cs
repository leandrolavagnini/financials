using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Financials.Domain.Budgets;
using Financials.Infrastructure.Auditing;
using Financials.Infrastructure.Households;
using Financials.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Financials.UnitTests.Budgets;

public sealed class BudgetEndpointsTests : IDisposable
{
    private const string Password = "Valid-Passw0rd!";

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly WebApplicationFactory<Program> root = new();
    private readonly WebApplicationFactory<Program> factory;

    public BudgetEndpointsTests()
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
                services.AddDbContext<ApplicationDbContext>((provider, options) => options
                    .UseSqlite(connection)
                    .AddInterceptors(
                        provider.GetRequiredService<GroupOwnershipInterceptor>(),
                        provider.GetRequiredService<AuditingInterceptor>()));
            });
        });
        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
    }

    [Fact]
    public async Task Should_OfferDefaultCategories_When_GroupIsNew()
    {
        using var client = await SignUpAsync("ana@example.test");

        var names = (await ListAsync(client, "/api/categories")).Select(category => Text(category, "name"));

        names.Order().ShouldBe(ExpenseCategory.DefaultNames.Order());
    }

    [Fact]
    public async Task Should_GiveDefaultsToNewGroup_When_RegisteringWhileSignedIn()
    {
        using var ana = await SignUpAsync("ana@example.test");

        var response = await ana.PostAsJsonAsync(
            "/api/auth/register",
            new { email = "bia@example.test", password = Password });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ListAsync(ana, "/api/categories")).Count.ShouldBe(ExpenseCategory.DefaultNames.Count);
    }

    [Fact]
    public async Task Should_ManageCategories_When_NamesAreUnique()
    {
        using var client = await SignUpAsync("ana@example.test");
        var leisure = await CategoryIdAsync(client, "Lazer");

        var duplicate = await client.PostAsJsonAsync("/api/categories", new { name = " moradia " });
        var created = await client.PostAsJsonAsync("/api/categories", new { name = "Pets" });
        var renameToTaken = await client.PutAsJsonAsync($"/api/categories/{leisure}", new { name = "PETS", isActive = true });
        var deactivated = await client.PutAsJsonAsync($"/api/categories/{leisure}", new { name = "Diversão", isActive = false });

        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        renameToTaken.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        deactivated.StatusCode.ShouldBe(HttpStatusCode.OK);
        var expense = await client.PostAsJsonAsync(
            "/api/fixed-expenses",
            new { name = "Cinema", categoryId = leisure, value = 50, month = "2027-01-01" });
        expense.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Should_KeepHistory_When_IncomeChanges()
    {
        using var client = await SignUpAsync("ana@example.test");
        var id = await CreateIncomeAsync(client);

        await SetAmountAsync(client, id, "2027-05-01", 5500);
        await SetAmountAsync(client, id, "2027-05-01", 5600);

        var march = (await ListAsync(client, "/api/incomes?month=2027-03-01")).ShouldHaveSingleItem();
        march.GetProperty("currentValue").GetDecimal().ShouldBe(5000);
        march.GetProperty("versions").EnumerateArray()
            .Select(version => version.GetProperty("value").GetDecimal())
            .ShouldBe([5000m, 5600m]);
    }

    [Fact]
    public async Task Should_RefuseNewValues_When_ItemIsClosed()
    {
        using var client = await SignUpAsync("ana@example.test");
        var id = await CreateIncomeAsync(client);

        var closed = await client.PostAsJsonAsync($"/api/incomes/{id}/close", new { month = "2027-06-01" });
        var update = await SetAmountAsync(client, id, "2027-07-01", 6000);

        closed.StatusCode.ShouldBe(HttpStatusCode.OK);
        update.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var june = (await ListAsync(client, "/api/incomes?month=2027-06-01")).ShouldHaveSingleItem();
        june.GetProperty("currentValue").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Theory]
    [InlineData("", 100)]
    [InlineData("Salário", 0)]
    [InlineData("Salário", -1)]
    public async Task Should_Reject_When_IncomeDataIsInvalid(string name, int value)
    {
        using var client = await SignUpAsync("ana@example.test");

        var response = await client.PostAsJsonAsync("/api/incomes", new { name, value, month = "2027-01-01" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Should_RequireAndChangeCategory_When_ExpenseIsFixed()
    {
        using var client = await SignUpAsync("ana@example.test");
        var housing = await CategoryIdAsync(client, "Moradia");
        var other = await CategoryIdAsync(client, "Outros");

        var missing = await client.PostAsJsonAsync(
            "/api/fixed-expenses",
            new { name = "Aluguel", value = 1800, month = "2027-01-01" });
        var created = await client.PostAsJsonAsync(
            "/api/fixed-expenses",
            new { name = "Aluguel", categoryId = housing, value = 1800, month = "2027-01-01" });
        var id = Text(await created.Content.ReadFromJsonAsync<JsonElement>(), "id");
        var changed = await client.PutAsJsonAsync($"/api/fixed-expenses/{id}/category", new { categoryId = other });

        missing.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        changed.StatusCode.ShouldBe(HttpStatusCode.OK);
        Text(await changed.Content.ReadFromJsonAsync<JsonElement>(), "categoryId").ShouldBe(other);
        (await ListAsync(client, "/api/incomes?month=2027-01-01")).ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_KeepRateHistory_When_PercentageChanges()
    {
        using var client = await SignUpAsync("ana@example.test");
        (await RateAsync(client, "2027-01-01")).ShouldBeNull();

        await client.PutAsJsonAsync("/api/investment-rates/2027-01-01", new { percentage = 20 });
        await client.PutAsJsonAsync("/api/investment-rates/2027-05-01", new { percentage = 30 });
        await client.PutAsJsonAsync("/api/investment-rates/2027-05-01", new { percentage = 25 });
        var invalid = await client.PutAsJsonAsync("/api/investment-rates/2027-06-01", new { percentage = 101 });

        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await RateAsync(client, "2027-04-01")).ShouldBe(20);
        (await RateAsync(client, "2027-06-01")).ShouldBe(25);
        var body = await client.GetFromJsonAsync<JsonElement>("/api/investment-rates?month=2027-06-01");
        body.GetProperty("versions").GetArrayLength().ShouldBe(2);
    }

    [Fact]
    public async Task Should_HideAndProtectRecords_When_GroupIsDifferent()
    {
        using var ana = await SignUpAsync("ana@example.test");
        using var bia = await SignUpAsync("bia@example.test");
        var income = await CreateIncomeAsync(ana);
        var category = await CategoryIdAsync(ana, "Lazer");

        var amount = await SetAmountAsync(bia, income, "2027-05-01", 1);
        var close = await bia.PostAsJsonAsync($"/api/incomes/{income}/close", new { month = "2027-05-01" });
        var rename = await bia.PutAsJsonAsync($"/api/categories/{category}", new { name = "Invadida", isActive = false });
        var use = await bia.PostAsJsonAsync(
            "/api/fixed-expenses",
            new { name = "Cinema", categoryId = category, value = 50, month = "2027-01-01" });

        amount.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        close.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        rename.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        use.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await ListAsync(bia, "/api/incomes?month=2027-05-01")).ShouldBeEmpty();
    }

    public void Dispose()
    {
        factory.Dispose();
        root.Dispose();
        connection.Dispose();
    }

    private async Task<HttpClient> SignUpAsync(string email)
    {
        var client = factory.CreateClient();
        var registration = await client.PostAsJsonAsync("/api/auth/register", new { email, password = Password });
        registration.StatusCode.ShouldBe(HttpStatusCode.Created);
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        return client;
    }

    private static string Text(JsonElement element, string property) => element.GetProperty(property).GetString()!;

    private static async Task<List<JsonElement>> ListAsync(HttpClient client, string path) =>
        (await client.GetFromJsonAsync<JsonElement>(path)).EnumerateArray().ToList();

    private static async Task<string> CategoryIdAsync(HttpClient client, string name) =>
        Text((await ListAsync(client, "/api/categories")).Single(category => Text(category, "name") == name), "id");

    private static async Task<string> CreateIncomeAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            "/api/incomes",
            new { name = "Salário", value = 5000, month = "2027-01-01" });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return Text(await response.Content.ReadFromJsonAsync<JsonElement>(), "id");
    }

    private static Task<HttpResponseMessage> SetAmountAsync(HttpClient client, string id, string month, decimal value) =>
        client.PutAsJsonAsync($"/api/incomes/{id}/amounts/{month}", new { value });

    private static async Task<decimal?> RateAsync(HttpClient client, string month)
    {
        var body = await client.GetFromJsonAsync<JsonElement>($"/api/investment-rates?month={month}");
        var current = body.GetProperty("current");
        return current.ValueKind == JsonValueKind.Null ? null : current.GetDecimal();
    }
}
