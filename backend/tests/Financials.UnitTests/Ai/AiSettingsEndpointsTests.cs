using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Financials.Application.Ai;
using Financials.Domain.Ai;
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

namespace Financials.UnitTests.Ai;

public sealed class AiSettingsEndpointsTests : IDisposable
{
    private const string Password = "Valid-Passw0rd!";
    private const string Path = "/api/ai-settings";
    private const string Key = "sk-secret-key-ABCD1234";

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly WebApplicationFactory<Program> root = new();
    private readonly WebApplicationFactory<Program> factory;
    private readonly FakeAiClient anthropic = new(AiProvider.Anthropic);
    private readonly FakeAiClient openAi = new(AiProvider.OpenAi);
    private readonly FakeAiClient gemini = new(AiProvider.Gemini);

    public AiSettingsEndpointsTests()
    {
        connection.Open();
        factory = root.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:Database", "Host=unused");
            builder.UseSetting("Jwt:SigningKey", new string('k', 32));
            builder.UseSetting("Logs:File:Enabled", "false");
            builder.UseSetting("Logs:Console:Enabled", "false");
            builder.UseSetting("AiProviders:TestTimeoutSeconds", "1");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
                services.AddDbContext<ApplicationDbContext>((provider, options) => options
                    .UseSqlite(connection)
                    .AddInterceptors(
                        provider.GetRequiredService<GroupOwnershipInterceptor>(),
                        provider.GetRequiredService<AuditingInterceptor>()));
                services.RemoveAll<IAiClient>();
                services.AddSingleton<IAiClient>(anthropic);
                services.AddSingleton<IAiClient>(openAi);
                services.AddSingleton<IAiClient>(gemini);
            });
        });
        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
    }

    [Fact]
    public async Task Should_RequireAuthentication()
    {
        using var client = factory.CreateClient();

        (await client.GetAsync(Path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Should_ReportNotConfigured_AndSuggestOneModelPerProvider_When_NothingIsSaved()
    {
        using var client = await SignUpAsync("ana@example.test");

        var view = await client.GetFromJsonAsync<JsonElement>(Path);

        view.GetProperty("configured").GetBoolean().ShouldBeFalse();
        view.GetProperty("keyUnreadable").GetBoolean().ShouldBeFalse();
        var defaults = view.GetProperty("defaults").EnumerateArray().ToList();
        defaults.Select(item => item.GetProperty("provider").GetString()).ShouldBe(["Anthropic", "OpenAi", "Gemini"]);
        defaults.ShouldAllBe(item => !string.IsNullOrWhiteSpace(item.GetProperty("model").GetString()));
    }

    [Fact]
    public async Task Should_ShareTheSettingsWithTheGroup_AndNeverReturnTheKey()
    {
        using var ana = await SignUpAsync("ana@example.test");

        var save = await ana.PutAsJsonAsync(Path, Body("Anthropic", "claude-x", Key));
        var saved = await save.Content.ReadAsStringAsync();
        var read = await ana.GetStringAsync(Path);

        save.StatusCode.ShouldBe(HttpStatusCode.OK);
        saved.ShouldNotContain(Key);
        read.ShouldNotContain(Key);
        var view = JsonDocument.Parse(read).RootElement;
        view.GetProperty("configured").GetBoolean().ShouldBeTrue();
        view.GetProperty("provider").GetString().ShouldBe("Anthropic");
        view.GetProperty("model").GetString().ShouldBe("claude-x");
        view.GetProperty("keySuffix").GetString().ShouldBe("1234");
    }

    [Fact]
    public async Task Should_StoreTheKeyEncrypted()
    {
        using var ana = await SignUpAsync("ana@example.test");
        await ana.PutAsJsonAsync(Path, Body("OpenAi", "gpt-x", Key));

        using var scope = factory.Services.CreateScope();
        var stored = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().AiSettings
            .IgnoreQueryFilters()
            .SingleAsync();

        stored.EncryptedKey.ShouldNotContain(Key);
        stored.EncryptedKey.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Should_ReplaceTheKeyAndProvider_When_SavingAgain()
    {
        using var ana = await SignUpAsync("ana@example.test");
        await ana.PutAsJsonAsync(Path, Body("Anthropic", "claude-x", Key));

        await ana.PutAsJsonAsync(Path, Body("Gemini", "gemini-x", "another-key-WXYZ"));

        var view = await ana.GetFromJsonAsync<JsonElement>(Path);
        view.GetProperty("provider").GetString().ShouldBe("Gemini");
        view.GetProperty("keySuffix").GetString().ShouldBe("WXYZ");
        await using var scope = factory.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().AiSettings.IgnoreQueryFilters().CountAsync())
            .ShouldBe(1);
    }

    [Fact]
    public async Task Should_KeepTheKey_When_OnlyTheModelChanges()
    {
        using var ana = await SignUpAsync("ana@example.test");
        await ana.PutAsJsonAsync(Path, Body("Anthropic", "claude-x", Key));

        var response = await ana.PutAsJsonAsync(Path, new { provider = "Anthropic", model = "claude-y" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var view = await ana.GetFromJsonAsync<JsonElement>(Path);
        view.GetProperty("model").GetString().ShouldBe("claude-y");
        view.GetProperty("keySuffix").GetString().ShouldBe("1234");
        var test = await ana.PostAsJsonAsync($"{Path}/test", new { provider = "Anthropic", model = "claude-y" });
        (await test.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("success").GetBoolean().ShouldBeTrue();
        anthropic.Calls.Last().ApiKey.ShouldBe(Key);
    }

    [Fact]
    public async Task Should_Refuse_When_NoKeyIsSavedAndNoneIsGiven()
    {
        using var ana = await SignUpAsync("ana@example.test");

        var response = await ana.PutAsJsonAsync(Path, new { provider = "Anthropic", model = "claude-x" });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await ana.GetFromJsonAsync<JsonElement>(Path)).GetProperty("configured").GetBoolean().ShouldBeFalse();
    }

    [Theory]
    [InlineData("""{"provider":"Anthropic","model":"","apiKey":"sk-secret-key-ABCD1234"}""")]
    [InlineData("""{"provider":"Anthropic","apiKey":"sk-secret-key-ABCD1234"}""")]
    [InlineData("""{"model":"claude-x","apiKey":"sk-secret-key-ABCD1234"}""")]
    [InlineData("""{"provider":"Cohere","model":"claude-x","apiKey":"sk-secret-key-ABCD1234"}""")]
    [InlineData("""{"provider":"7","model":"claude-x","apiKey":"sk-secret-key-ABCD1234"}""")]
    [InlineData("""{"provider":"Anthropic","model":"a/b","apiKey":"sk-secret-key-ABCD1234"}""")]
    [InlineData("""{"provider":"Anthropic","model":"claude-x","apiKey":"short"}""")]
    public async Task Should_Reject_When_DataIsInvalid(string json)
    {
        using var ana = await SignUpAsync("ana@example.test");

        var save = await ana.PutAsync(Path, new StringContent(json, new MediaTypeHeaderValue("application/json")));
        var test = await ana.PostAsync($"{Path}/test", new StringContent(json, new MediaTypeHeaderValue("application/json")));

        save.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        test.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Should_IsolateGroups()
    {
        using var ana = await SignUpAsync("ana@example.test");
        using var bia = await SignUpAsync("bia@example.test");
        await ana.PutAsJsonAsync(Path, Body("Anthropic", "claude-x", Key));

        (await bia.GetFromJsonAsync<JsonElement>(Path)).GetProperty("configured").GetBoolean().ShouldBeFalse();
        await bia.PutAsJsonAsync(Path, Body("Gemini", "gemini-x", "bia-key-00000009"));
        (await ana.GetFromJsonAsync<JsonElement>(Path)).GetProperty("provider").GetString().ShouldBe("Anthropic");
        (await bia.DeleteAsync(Path)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ana.GetFromJsonAsync<JsonElement>(Path)).GetProperty("configured").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task Should_RemoveTheSettings()
    {
        using var ana = await SignUpAsync("ana@example.test");
        await ana.PutAsJsonAsync(Path, Body("Anthropic", "claude-x", Key));

        (await ana.DeleteAsync(Path)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ana.DeleteAsync(Path)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ana.GetFromJsonAsync<JsonElement>(Path)).GetProperty("configured").GetBoolean().ShouldBeFalse();
        await using var scope = factory.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().AiSettings.IgnoreQueryFilters().CountAsync())
            .ShouldBe(0);
    }

    [Fact]
    public async Task Should_TreatAnUnreadableKeyAsNotConfigured_AndAskForANewOne()
    {
        using var ana = await SignUpAsync("ana@example.test");
        await ana.PutAsJsonAsync(Path, Body("Anthropic", "claude-x", Key));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().AiSettings
                .IgnoreQueryFilters()
                .ExecuteUpdateAsync(update => update.SetProperty(settings => settings.EncryptedKey, "garbage"));
        }

        var view = await ana.GetFromJsonAsync<JsonElement>(Path);
        var keepKey = await ana.PutAsJsonAsync(Path, new { provider = "Anthropic", model = "claude-y" });
        var test = await ana.PostAsJsonAsync($"{Path}/test", new { provider = "Anthropic", model = "claude-x" });
        var renew = await ana.PutAsJsonAsync(Path, Body("Anthropic", "claude-x", Key));

        view.GetProperty("configured").GetBoolean().ShouldBeFalse();
        view.GetProperty("keyUnreadable").GetBoolean().ShouldBeTrue();
        view.GetProperty("provider").GetString().ShouldBe("Anthropic");
        view.GetProperty("keySuffix").ValueKind.ShouldBe(JsonValueKind.Null);
        keepKey.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        test.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        renew.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ana.GetFromJsonAsync<JsonElement>(Path)).GetProperty("configured").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task Should_TestUnsavedValues_WithoutChangingTheSavedSettings()
    {
        using var ana = await SignUpAsync("ana@example.test");
        await ana.PutAsJsonAsync(Path, Body("Anthropic", "claude-x", Key));

        var response = await ana.PostAsJsonAsync($"{Path}/test", Body("OpenAi", "gpt-x", "typed-key-00005555"));
        var text = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(text).RootElement.GetProperty("success").GetBoolean().ShouldBeTrue();
        text.ShouldNotContain("typed-key-00005555");
        openAi.Calls.Single().ShouldBe(new AiCredentials("gpt-x", "typed-key-00005555"));
        var view = await ana.GetFromJsonAsync<JsonElement>(Path);
        view.GetProperty("provider").GetString().ShouldBe("Anthropic");
        view.GetProperty("keySuffix").GetString().ShouldBe("1234");
    }

    [Fact]
    public async Task Should_NotUseTheSavedKey_When_TestingAnotherProviderWithoutKey()
    {
        using var ana = await SignUpAsync("ana@example.test");
        await ana.PutAsJsonAsync(Path, Body("Anthropic", "claude-x", Key));

        var response = await ana.PostAsJsonAsync($"{Path}/test", new { provider = "OpenAi", model = "gpt-x" });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        openAi.Calls.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(AiFailure.InvalidKey, "InvalidKey")]
    [InlineData(AiFailure.UnknownModel, "UnknownModel")]
    [InlineData(AiFailure.RateLimited, "RateLimited")]
    public async Task Should_ReportTheFailureWithoutTheKey_When_TheProviderRefuses(AiFailure failure, string code)
    {
        using var ana = await SignUpAsync("ana@example.test");
        gemini.Behavior = _ => throw new AiProviderException(failure);

        var response = await ana.PostAsJsonAsync($"{Path}/test", Body("Gemini", "gemini-x", Key));
        var text = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var outcome = JsonDocument.Parse(text).RootElement;
        outcome.GetProperty("success").GetBoolean().ShouldBeFalse();
        outcome.GetProperty("failure").GetString().ShouldBe(code);
        text.ShouldNotContain(Key);
    }

    [Fact]
    public async Task Should_ReportUnavailable_When_TheProviderDoesNotAnswerInTime()
    {
        using var ana = await SignUpAsync("ana@example.test");
        anthropic.Behavior = async token => await Task.Delay(TimeSpan.FromSeconds(30), token);

        var response = await ana.PostAsJsonAsync($"{Path}/test", Body("Anthropic", "claude-x", Key));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var outcome = await response.Content.ReadFromJsonAsync<JsonElement>();
        outcome.GetProperty("success").GetBoolean().ShouldBeFalse();
        outcome.GetProperty("failure").GetString().ShouldBe("Unavailable");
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

    private static object Body(string provider, string model, string apiKey) => new { provider, model, apiKey };

    private sealed class FakeAiClient(AiProvider provider) : IAiClient
    {
        public AiProvider Provider => provider;

        public List<AiCredentials> Calls { get; } = [];

        public Func<CancellationToken, Task> Behavior { get; set; } = _ => Task.CompletedTask;

        public async Task<string> CompleteAsync(
            AiCredentials credentials,
            AiPrompt prompt,
            CancellationToken cancellationToken)
        {
            Calls.Add(credentials);
            await Behavior(cancellationToken);
            return "ok";
        }
    }
}
