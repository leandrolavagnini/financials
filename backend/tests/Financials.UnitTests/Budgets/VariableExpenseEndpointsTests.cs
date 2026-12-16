using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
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

public sealed class VariableExpenseEndpointsTests : IDisposable
{
    private const string Password = "Valid-Passw0rd!";
    private const string Path = "/api/variable-expenses";

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly WebApplicationFactory<Program> root = new();
    private readonly WebApplicationFactory<Program> factory;

    public VariableExpenseEndpointsTests()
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
    public async Task Should_CountOnlyTheMonth_When_DatesAreAtItsEdges()
    {
        using var client = await SignUpAsync("ana@example.test");
        var category = await CategoryIdAsync(client, "Lazer");
        foreach (var date in new[] { "2027-04-30", "2027-05-01", "2027-05-31", "2027-06-01" })
        {
            await CreateAsync(client, category, date);
        }

        var may = await MonthAsync(client, "2027-05-01");
        var march = await MonthAsync(client, "2027-03-01");

        may.GetProperty("total").GetDecimal().ShouldBe(20.50m);
        may.GetProperty("expenses").EnumerateArray().Select(item => Text(item, "date"))
            .ShouldBe(["2027-05-31", "2027-05-01"]);
        march.GetProperty("total").GetDecimal().ShouldBe(0);
        march.GetProperty("expenses").GetArrayLength().ShouldBe(0);
    }

    [Theory]
    [InlineData("", 10)]
    [InlineData("Cinema", 0)]
    public async Task Should_Reject_When_DataIsInvalid(string description, int value)
    {
        using var client = await SignUpAsync("ana@example.test");
        var category = await CategoryIdAsync(client, "Lazer");

        var response = await client.PostAsJsonAsync(
            Path,
            new { description, value, date = "2027-05-01", categoryId = category });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Should_MoveBetweenMonths_When_DateChanges()
    {
        using var client = await SignUpAsync("ana@example.test");
        var category = await CategoryIdAsync(client, "Lazer");
        var id = await CreateAsync(client, category, "2027-05-10");

        var response = await client.PutAsJsonAsync($"{Path}/{id}", Body(category, "2027-06-10"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await MonthAsync(client, "2027-05-01")).GetProperty("total").GetDecimal().ShouldBe(0);
        (await MonthAsync(client, "2027-06-01")).GetProperty("total").GetDecimal().ShouldBe(10.25m);
    }

    [Fact]
    public async Task Should_StopCounting_When_Deleted()
    {
        using var client = await SignUpAsync("ana@example.test");
        var id = await CreateAsync(client, await CategoryIdAsync(client, "Lazer"), "2027-05-10");

        var response = await client.DeleteAsync($"{Path}/{id}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await MonthAsync(client, "2027-05-01")).GetProperty("expenses").GetArrayLength().ShouldBe(0);
        (await client.DeleteAsync($"{Path}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Should_KeepDeactivatedCategory_When_EditingButNotWhenCreating()
    {
        using var client = await SignUpAsync("ana@example.test");
        var category = await CategoryIdAsync(client, "Lazer");
        var id = await CreateAsync(client, category, "2027-05-10");
        await client.PutAsJsonAsync($"/api/categories/{category}", new { name = "Lazer", isActive = false });

        var edit = await client.PutAsJsonAsync($"{Path}/{id}", Body(category, "2027-05-11"));
        var create = await client.PostAsJsonAsync(Path, Body(category, "2027-05-12"));

        edit.StatusCode.ShouldBe(HttpStatusCode.OK);
        create.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Should_HideAndProtectExpenses_When_GroupIsDifferent()
    {
        using var ana = await SignUpAsync("ana@example.test");
        using var bia = await SignUpAsync("bia@example.test");
        var category = await CategoryIdAsync(ana, "Lazer");
        var id = await CreateAsync(ana, category, "2027-05-10");
        var own = await CategoryIdAsync(bia, "Lazer");

        var edit = await bia.PutAsJsonAsync($"{Path}/{id}", Body(own, "2027-05-10"));
        var delete = await bia.DeleteAsync($"{Path}/{id}");
        var foreign = await bia.PostAsJsonAsync(Path, Body(category, "2027-05-10"));

        edit.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        delete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        foreign.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await MonthAsync(bia, "2027-05-01")).GetProperty("expenses").GetArrayLength().ShouldBe(0);
        (await MonthAsync(ana, "2027-05-01")).GetProperty("total").GetDecimal().ShouldBe(10.25m);
    }

    [Fact]
    public async Task Should_SummarizeOnlyTheOwnGroup()
    {
        using var ana = await SignUpAsync("ana@example.test");
        using var bia = await SignUpAsync("bia@example.test");
        await CreateAsync(ana, await CategoryIdAsync(ana, "Lazer"), "2027-05-10");

        var own = await ana.GetFromJsonAsync<JsonElement>("/api/summary?month=2027-05-01");
        var other = await bia.GetFromJsonAsync<JsonElement>("/api/summary?month=2027-05-01");

        own.GetProperty("variableExpenses").GetDecimal().ShouldBe(10.25m);
        own.GetProperty("categories").GetArrayLength().ShouldBe(1);
        other.GetProperty("variableExpenses").GetDecimal().ShouldBe(0);
        other.GetProperty("categories").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task Should_ReportManualSource_When_ExpenseIsTypedByHand()
    {
        using var client = await SignUpAsync("ana@example.test");
        var category = await CategoryIdAsync(client, "Lazer");
        await CreateAsync(client, category, "2027-05-10");

        var month = await MonthAsync(client, "2027-05-01");

        Text(month.GetProperty("expenses")[0], "source").ShouldBe("Manual");
    }

    [Fact]
    public async Task Should_KeepSourceAndImportKey_When_AnImportedExpenseIsEdited()
    {
        using var client = await SignUpAsync("ana@example.test");
        var category = await CategoryIdAsync(client, "Lazer");
        var other = await CategoryIdAsync(client, "Outros");
        var id = await CreateAsync(client, category, "2027-05-10");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().VariableExpenses
                .IgnoreQueryFilters()
                .ExecuteUpdateAsync(update => update
                    .SetProperty(expense => expense.Source, Financials.Domain.Budgets.ExpenseSource.Import)
                    .SetProperty(expense => expense.ImportKey, "key-1"));
        }

        var response = await client.PutAsJsonAsync($"{Path}/{id}", Body(other, "2027-05-11"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var edited = (await MonthAsync(client, "2027-05-01")).GetProperty("expenses")[0];
        Text(edited, "source").ShouldBe("Import");
        Text(edited, "categoryId").ShouldBe(other);
        await using var check = factory.Services.CreateAsyncScope();
        var stored = await check.ServiceProvider.GetRequiredService<ApplicationDbContext>().VariableExpenses
            .IgnoreQueryFilters()
            .SingleAsync();
        stored.ImportKey.ShouldBe("key-1");
        stored.Date.ShouldBe(new DateOnly(2027, 5, 11));
    }

    [Fact]
    public async Task Should_CountEachMonth_When_PurchaseIsSplit()
    {
        using var client = await SignUpAsync("ana@example.test");
        var category = await CategoryIdAsync(client, "Lazer");

        var response = await client.PostAsJsonAsync(
            Path,
            new { description = "TV", value = 100m, date = "2027-01-31", categoryId = category, installments = 3 });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var expected = new[] { ("2027-01-01", "2027-01-31", 33.34m), ("2027-02-01", "2027-02-28", 33.33m), ("2027-03-01", "2027-03-31", 33.33m) };
        foreach (var (month, date, value) in expected)
        {
            var expense = (await MonthAsync(client, month)).GetProperty("expenses")[0];
            Text(expense, "date").ShouldBe(date);
            expense.GetProperty("value").GetDecimal().ShouldBe(value);
            expense.GetProperty("installmentCount").GetInt32().ShouldBe(3);
        }

        (await MonthAsync(client, "2027-04-01")).GetProperty("total").GetDecimal().ShouldBe(0);
    }

    [Theory]
    [InlineData(100, 1)]
    [InlineData(100, 49)]
    [InlineData(0.02, 3)]
    public async Task Should_Reject_When_InstallmentsAreInvalid(double value, int installments)
    {
        using var client = await SignUpAsync("ana@example.test");
        var category = await CategoryIdAsync(client, "Lazer");

        var response = await client.PostAsJsonAsync(
            Path,
            new { description = "TV", value, date = "2027-05-01", categoryId = category, installments });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("?allInstallments=true", -1)]
    public async Task Should_DeleteOneOrAllInstallments(string query, int remaining)
    {
        using var client = await SignUpAsync("ana@example.test");
        var category = await CategoryIdAsync(client, "Lazer");
        var response = await client.PostAsJsonAsync(
            Path,
            new { description = "TV", value = 100m, date = "2027-05-10", categoryId = category, installments = 2 });
        var id = Text(await response.Content.ReadFromJsonAsync<JsonElement>(), "id");

        (await client.DeleteAsync($"{Path}/{id}{query}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await MonthAsync(client, "2027-05-01")).GetProperty("total").GetDecimal().ShouldBe(0);
        (await MonthAsync(client, "2027-06-01")).GetProperty("total").GetDecimal()
            .ShouldBe(remaining == 0 ? 50m : 0m);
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

    private static object Body(string categoryId, string date) =>
        new { description = "Cinema", value = 10.25m, date, categoryId };

    private static string Text(JsonElement element, string property) => element.GetProperty(property).GetString()!;

    private static Task<JsonElement> MonthAsync(HttpClient client, string month) =>
        client.GetFromJsonAsync<JsonElement>($"{Path}?month={month}");

    private static async Task<string> CategoryIdAsync(HttpClient client, string name) =>
        Text(
            (await client.GetFromJsonAsync<JsonElement>("/api/categories")).EnumerateArray()
                .Single(category => Text(category, "name") == name),
            "id");

    private static async Task<string> CreateAsync(HttpClient client, string categoryId, string date)
    {
        var response = await client.PostAsJsonAsync(Path, Body(categoryId, date));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return Text(await response.Content.ReadFromJsonAsync<JsonElement>(), "id");
    }
}
