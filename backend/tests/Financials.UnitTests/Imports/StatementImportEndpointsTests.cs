using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Financials.Application.Ai;
using Financials.Application.Imports;
using Financials.Domain.Households;
using Financials.Infrastructure.Auditing;
using Financials.Infrastructure.Households;
using Financials.Infrastructure.Imports;
using Financials.Infrastructure.Persistence;
using Financials.UnitTests.Ai;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Financials.UnitTests.Imports;

public sealed class StatementImportEndpointsTests : IDisposable
{
    private const string Password = "Valid-Passw0rd!";
    private const string Analyze = "/api/statement-imports/analyze";
    private const string Confirm = "/api/statement-imports";

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly WebApplicationFactory<Program> root = new();
    private readonly WebApplicationFactory<Program> factory;
    private readonly FakeGateway gateway = new();
    private readonly ListLogger<StatementImportService> logs = new();

    public StatementImportEndpointsTests()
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
                services.RemoveAll<IAiGateway>();
                services.AddSingleton<IAiGateway>(gateway);
                services.RemoveAll<Microsoft.Extensions.Logging.ILogger<StatementImportService>>();
                services.AddSingleton<Microsoft.Extensions.Logging.ILogger<StatementImportService>>(logs);
            });
        });
        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
    }

    private const string Ofx = """
        <OFX><BANKTRANLIST>
        <STMTTRN><DTPOSTED>20270405<TRNAMT>-45.90<MEMO>PADARIA CENTRO</STMTTRN>
        <STMTTRN><DTPOSTED>20270506<TRNAMT>-120.00<MEMO>OFICINA SECRETA</STMTTRN>
        <STMTTRN><DTPOSTED>20270507<TRNAMT>-900.00<MEMO>PAGAMENTO FATURA CARTAO</STMTTRN>
        <STMTTRN><DTPOSTED>20270508<TRNAMT>3500.00<MEMO>SALARIO</STMTTRN>
        </BANKTRANLIST></OFX>
        """;

    [Fact]
    public async Task Should_ReturnAPreviewWithoutCreatingAnything_When_AnOfxIsSent()
    {
        using var client = await SignUpAsync("ana@example.test");
        var ids = await CategoryIdsAsync(client);
        gateway.Reply = Classify(ids);

        var response = await UploadAsync(client, "extrato.ofx", Ofx);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var preview = await response.Content.ReadFromJsonAsync<JsonElement>();
        preview.GetProperty("format").GetString().ShouldBe("Ofx");
        preview.GetProperty("omitted").GetInt32().ShouldBe(0);
        var entries = preview.GetProperty("entries").EnumerateArray().ToList();
        entries.Select(entry => entry.GetProperty("description").GetString())
            .ShouldBe(["PADARIA CENTRO", "OFICINA SECRETA", "PAGAMENTO FATURA CARTAO", "SALARIO"]);
        entries.Select(entry => entry.GetProperty("status").GetString())
            .ShouldBe(["New", "New", "NotExpense", "NotExpense"]);
        entries[0].GetProperty("categoryId").GetString().ShouldBe(ids["Alimentação"]);
        entries[1].GetProperty("categoryId").GetString().ShouldBe(ids["Outros"]);
        entries[2].GetProperty("reason").GetString().ShouldBe("Pagamento da fatura");
        entries[3].GetProperty("reason").GetString().ShouldBe(OfxStatementReader.IncomeReason);
        (await CountExpensesAsync(client, "2027-04-01", "2027-05-01")).ShouldBe(0);
    }

    [Fact]
    public async Task Should_MapCsvColumnsWithTheAiAndThenClassify()
    {
        using var client = await SignUpAsync("ana@example.test");
        var ids = await CategoryIdsAsync(client);
        gateway.Reply = prompt => prompt.Schema!.Name == "csv_mapping"
            ? """{"firstDataRow":1,"dateColumn":0,"descriptionColumn":1,"valueColumn":2,"expensesAreNegative":true,"dateOrder":"DMY","decimalSeparator":","}"""
            : Classify(ids)(prompt);

        var response = await UploadAsync(client, "extrato.csv", "Data;Historico;Valor\n05/04/2027;PADARIA CENTRO;-45,90\n06/04/2027;SALARIO;3.500,00\n");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var entries = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("entries").EnumerateArray().ToList();
        entries.Select(entry => entry.GetProperty("status").GetString()).ShouldBe(["New", "NotExpense"]);
        entries[0].GetProperty("value").GetDecimal().ShouldBe(45.90m);
        gateway.Prompts.Select(prompt => prompt.Schema!.Name).ShouldBe(["csv_mapping", "classification"]);
    }

    [Fact]
    public async Task Should_ReadAPdfInOneCallAndFillTheFallbackCategory()
    {
        using var client = await SignUpAsync("ana@example.test");
        var ids = await CategoryIdsAsync(client);
        gateway.Reply = _ => $$"""
            {"periodEndYear":2027,"periodEndMonth":5,"entries":[
              {"day":10,"month":5,"year":null,"description":"MERCADO","amount":80,"isExpense":true,"reason":"","categoryId":"{{ids["Alimentação"]}}"},
              {"day":11,"month":5,"year":null,"description":"LOJA","amount":30,"isExpense":true,"reason":"","categoryId":""}
            ]}
            """;

        var response = await UploadAsync(client, "fatura.pdf", "%PDF-1.7 fake");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var entries = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("entries").EnumerateArray().ToList();
        entries[0].GetProperty("date").GetString().ShouldBe("2027-05-10");
        entries[0].GetProperty("categoryId").GetString().ShouldBe(ids["Alimentação"]);
        entries[1].GetProperty("categoryId").GetString().ShouldBe(ids["Outros"]);
        gateway.Prompts.Count.ShouldBe(1);
        gateway.Prompts[0].Document!.MediaType.ShouldBe("application/pdf");
    }

    [Theory]
    [InlineData("notas.txt", "x", HttpStatusCode.UnsupportedMediaType, "unsupported-file")]
    [InlineData("sem-extensao", "x", HttpStatusCode.UnsupportedMediaType, "unsupported-file")]
    [InlineData("vazio.ofx", "", HttpStatusCode.UnprocessableEntity, "unreadable-file")]
    [InlineData("quebrado.ofx", "not an ofx", HttpStatusCode.UnprocessableEntity, "unreadable-file")]
    [InlineData("quebrado.pdf", "not a pdf at all", HttpStatusCode.UnprocessableEntity, "unreadable-file")]
    [InlineData("protegido.pdf", "%PDF-1.7 trailer << /Encrypt 5 0 R >>", HttpStatusCode.UnprocessableEntity, "unreadable-file")]
    public async Task Should_RefuseWithACode_When_TheFileCannotBeUsed(string name, string content, HttpStatusCode status, string code)
    {
        using var client = await SignUpAsync("ana@example.test");

        var response = await UploadAsync(client, name, content);

        response.StatusCode.ShouldBe(status);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe(code);
        gateway.Prompts.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_RefuseFilesOverTenMegabytes()
    {
        using var client = await SignUpAsync("ana@example.test");

        var response = await UploadAsync(client, "grande.ofx", new string('a', 10 * 1024 * 1024 + 1));

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("file-too-large");
        gateway.Prompts.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_RefuseTooManyEntries()
    {
        using var client = await SignUpAsync("ana@example.test");
        var lines = string.Concat(Enumerable.Range(0, 1001).Select(i => $"<STMTTRN><DTPOSTED>20270405<TRNAMT>-1.00<MEMO>ITEM {i}</STMTTRN>\n"));

        var response = await UploadAsync(client, "muito.ofx", $"<OFX>{lines}</OFX>");

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        gateway.Prompts.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_AskToConfigureTheAi_When_TheGroupHasNone()
    {
        using var client = await SignUpAsync("ana@example.test");
        gateway.Configured = false;

        var response = await UploadAsync(client, "extrato.ofx", Ofx);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("ai-not-configured");
        gateway.Prompts.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_ReportAProviderError_WithoutLeakingTheFileOrTheKey()
    {
        using var client = await SignUpAsync("ana@example.test");
        gateway.Reply = _ => throw new AiProviderException(AiFailure.RateLimited);

        var response = await UploadAsync(client, "extrato.ofx", Ofx);
        var text = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        JsonDocument.Parse(text).RootElement.GetProperty("code").GetString().ShouldBe("provider-error");
        text.ShouldNotContain("OFICINA SECRETA");
        logs.Messages.ShouldNotBeEmpty();
        logs.Messages.ShouldAllBe(message => !message.Contains("OFICINA") && !message.Contains("PADARIA") && !message.Contains("45.90"));
    }

    [Fact]
    public async Task Should_NeverLogTheContentOfAFile_OnSuccess()
    {
        using var client = await SignUpAsync("ana@example.test");
        gateway.Reply = Classify(await CategoryIdsAsync(client));

        (await UploadAsync(client, "extrato.ofx", Ofx)).StatusCode.ShouldBe(HttpStatusCode.OK);

        logs.Messages.ShouldNotBeEmpty();
        logs.Messages.ShouldAllBe(message => !message.Contains("OFICINA") && !message.Contains("PADARIA") && !message.Contains("120"));
        logs.Messages.ShouldContain(message => message.Contains("4 entries"));
    }

    [Fact]
    public async Task Should_CreateTheMarkedEntriesAsImportedExpenses_InTheMonthOfEachDate()
    {
        using var client = await SignUpAsync("ana@example.test");
        var ids = await CategoryIdsAsync(client);

        var response = await client.PostAsJsonAsync(Confirm, new
        {
            entries = new object[]
            {
                new { date = "2027-04-30", description = "  Padaria   Centro ", value = 45.90m, categoryId = ids["Alimentação"] },
                new { date = "2027-05-01", description = "Oficina", value = 120m, categoryId = ids["Outros"] }
            }
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("created").GetInt32().ShouldBe(2);
        var april = await client.GetFromJsonAsync<JsonElement>("/api/variable-expenses?month=2027-04-01");
        var may = await client.GetFromJsonAsync<JsonElement>("/api/variable-expenses?month=2027-05-01");
        april.GetProperty("total").GetDecimal().ShouldBe(45.90m);
        may.GetProperty("total").GetDecimal().ShouldBe(120m);
        april.GetProperty("expenses")[0].GetProperty("source").GetString().ShouldBe("Import");
        april.GetProperty("expenses")[0].GetProperty("description").GetString().ShouldBe("Padaria Centro");
        var summary = await client.GetFromJsonAsync<JsonElement>("/api/summary?month=2027-05-01");
        summary.GetProperty("variableExpenses").GetDecimal().ShouldBe(120m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Should_RefuseTheWholeBatch_When_AnEntryIsInvalid(int value)
    {
        using var client = await SignUpAsync("ana@example.test");
        var ids = await CategoryIdsAsync(client);

        var response = await client.PostAsJsonAsync(Confirm, new
        {
            entries = new object[]
            {
                new { date = "2027-05-01", description = "Boa", value = 10m, categoryId = ids["Outros"] },
                new { date = "2027-05-02", description = "Ruim", value, categoryId = ids["Outros"] }
            }
        });
        var emptyDescription = await client.PostAsJsonAsync(Confirm, new
        {
            entries = new[] { new { date = "2027-05-01", description = "", value = 10m, categoryId = ids["Outros"] } }
        });
        var empty = await client.PostAsJsonAsync(Confirm, new { entries = Array.Empty<object>() });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        emptyDescription.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        empty.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("ntries[1]");
        (await CountExpensesAsync(client, "2027-05-01", "2027-06-01")).ShouldBe(0);
    }

    [Fact]
    public async Task Should_RefuseTheWholeBatchAndNameTheEntry_When_ACategoryIsInactiveOrForeign()
    {
        using var ana = await SignUpAsync("ana@example.test");
        using var bia = await SignUpAsync("bia@example.test");
        var ids = await CategoryIdsAsync(ana);
        var foreign = (await CategoryIdsAsync(bia))["Outros"];
        await ana.PutAsJsonAsync($"/api/categories/{ids["Lazer"]}", new { name = "Lazer", isActive = false });

        foreach (var (category, index) in new[] { (ids["Lazer"], 1), (foreign, 1) })
        {
            var response = await ana.PostAsJsonAsync(Confirm, new
            {
                entries = new object[]
                {
                    new { date = "2027-05-01", description = "A", value = 10m, categoryId = ids["Outros"] },
                    new { date = "2027-05-02", description = "B", value = 10m, categoryId = category }
                }
            });

            response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("entryIndex").GetInt32().ShouldBe(index);
        }

        (await CountExpensesAsync(ana, "2027-05-01", "2027-06-01")).ShouldBe(0);
    }

    [Fact]
    public async Task Should_MarkEverythingAsDuplicate_When_TheSameFileIsSentAgain_AndSaveOnlyWhatIsMarked()
    {
        using var client = await SignUpAsync("ana@example.test");
        var ids = await CategoryIdsAsync(client);
        gateway.Reply = Classify(ids);
        await ImportAllNewAsync(client);

        var again = await PreviewAsync(client, "extrato.ofx", Ofx);

        again.Select(entry => Text(entry, "status")).ShouldBe(["Duplicate", "Duplicate", "NotExpense", "NotExpense"]);
        var forced = await client.PostAsJsonAsync(Confirm, new
        {
            entries = new[] { new { date = "2027-04-05", description = "PADARIA CENTRO", value = 45.90m, categoryId = ids["Alimentação"] } }
        });
        forced.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await CountExpensesAsync(client, "2027-04-01", "2027-05-01")).ShouldBe(2);
    }

    [Fact]
    public async Task Should_StillDetectTheDuplicate_When_TheImportedExpenseWasEditedLater()
    {
        using var client = await SignUpAsync("ana@example.test");
        var ids = await CategoryIdsAsync(client);
        gateway.Reply = Classify(ids);
        await ImportAllNewAsync(client);
        var april = await client.GetFromJsonAsync<JsonElement>("/api/variable-expenses?month=2027-04-01");
        var id = Text(april.GetProperty("expenses")[0], "id");

        await client.PutAsJsonAsync(
            $"/api/variable-expenses/{id}",
            new { description = "Pão e leite", value = 50m, date = "2027-04-06", categoryId = ids["Lazer"] });
        var again = await PreviewAsync(client, "extrato.ofx", Ofx);

        Text(again[0], "status").ShouldBe("Duplicate");
    }

    [Fact]
    public async Task Should_KeepIdenticalPurchasesImportable_UntilAsManyWereImportedAsTheFileHas()
    {
        using var client = await SignUpAsync("ana@example.test");
        var ids = await CategoryIdsAsync(client);
        gateway.Reply = Classify(ids);
        const string twoCoffees = """
            <OFX><STMTTRN><DTPOSTED>20270410<TRNAMT>-5.00<MEMO>CAFE</STMTTRN>
            <STMTTRN><DTPOSTED>20270410<TRNAMT>-5.00<MEMO>CAFE</STMTTRN></OFX>
            """;
        (await PreviewAsync(client, "a.ofx", twoCoffees)).Select(entry => Text(entry, "status")).ShouldBe(["New", "New"]);
        await client.PostAsJsonAsync(Confirm, new
        {
            entries = new[] { new { date = "2027-04-10", description = "CAFE", value = 5m, categoryId = ids["Outros"] } }
        });

        var preview = await PreviewAsync(client, "a.ofx", twoCoffees);

        preview.Select(entry => Text(entry, "status")).ShouldBe(["Duplicate", "New"]);
    }

    [Fact]
    public async Task Should_NotSeeTheDuplicatesOfAnotherGroup()
    {
        using var ana = await SignUpAsync("ana@example.test");
        using var bia = await SignUpAsync("bia@example.test");
        gateway.Reply = Classify(await CategoryIdsAsync(ana));
        await ImportAllNewAsync(ana);

        var preview = await PreviewAsync(bia, "extrato.ofx", Ofx);

        preview.Select(entry => Text(entry, "status")).ShouldBe(["New", "New", "NotExpense", "NotExpense"]);
    }

    [Fact]
    public async Task Should_MoveAnImportedExpenseToAnotherCategory_AndKeepItImported()
    {
        using var client = await SignUpAsync("ana@example.test");
        var ids = await CategoryIdsAsync(client);
        await client.PostAsJsonAsync(Confirm, new
        {
            entries = new[] { new { date = "2027-05-10", description = "Uber", value = 40m, categoryId = ids["Outros"] } }
        });
        var imported = (await client.GetFromJsonAsync<JsonElement>("/api/variable-expenses?month=2027-05-01")).GetProperty("expenses")[0];

        var response = await client.PutAsJsonAsync(
            $"/api/variable-expenses/{Text(imported, "id")}",
            new { description = "Uber", value = 40m, date = "2027-05-10", categoryId = ids["Transporte"] });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var summary = await client.GetFromJsonAsync<JsonElement>("/api/summary?month=2027-05-01");
        var byCategory = summary.GetProperty("categories").EnumerateArray().ToDictionary(
            category => Text(category, "categoryId"),
            category => category);
        byCategory.Keys.ShouldBe([ids["Transporte"]]);
        var after = (await client.GetFromJsonAsync<JsonElement>("/api/variable-expenses?month=2027-05-01")).GetProperty("expenses")[0];
        Text(after, "source").ShouldBe("Import");
    }

    [Fact]
    public async Task Should_RequireAuthentication()
    {
        using var client = factory.CreateClient();

        (await client.PostAsync(Analyze, new MultipartFormDataContent())).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsJsonAsync(Confirm, new { entries = Array.Empty<object>() })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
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

    private static Func<AiPrompt, string> Classify(Dictionary<string, string> ids) => prompt =>
    {
        var items = prompt.User.Split('\n')
            .Select(line => line.Split(": ", 2))
            .Where(parts => parts.Length == 2 && int.TryParse(parts[0], out _) && !Guid.TryParse(parts[0], out _))
            .Select(parts =>
            {
                var description = parts[1].Trim();
                var (category, expense, reason) = description switch
                {
                    var d when d.Contains("FATURA") => (ids["Outros"], false, "Pagamento da fatura"),
                    var d when d.Contains("PADARIA") => (ids["Alimentação"], true, ""),
                    _ => (ids["Outros"], true, "")
                };
                return (JsonNode)new JsonObject
                {
                    ["index"] = int.Parse(parts[0]),
                    ["categoryId"] = category,
                    ["isExpense"] = expense,
                    ["reason"] = reason
                };
            })
            .ToArray();
        return new JsonObject { ["items"] = new JsonArray(items) }.ToJsonString();
    };

    private async Task ImportAllNewAsync(HttpClient client)
    {
        var preview = await PreviewAsync(client, "extrato.ofx", Ofx);
        var entries = preview.Where(entry => Text(entry, "status") == "New").Select(entry => new
        {
            date = Text(entry, "date"),
            description = Text(entry, "description"),
            value = entry.GetProperty("value").GetDecimal(),
            categoryId = Text(entry, "categoryId")
        }).ToArray();
        (await client.PostAsJsonAsync(Confirm, new { entries })).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task<List<JsonElement>> PreviewAsync(HttpClient client, string name, string content)
    {
        var response = await UploadAsync(client, name, content);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("entries").EnumerateArray().ToList();
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, string name, string content)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", name);
        return await client.PostAsync(Analyze, form);
    }

    private static async Task<Dictionary<string, string>> CategoryIdsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/categories")).EnumerateArray()
            .ToDictionary(category => Text(category, "name"), category => Text(category, "id"));

    private static string Text(JsonElement element, string property) => element.GetProperty(property).GetString()!;

    private static async Task<int> CountExpensesAsync(HttpClient client, string from, string to)
    {
        var first = await client.GetFromJsonAsync<JsonElement>($"/api/variable-expenses?month={from}");
        return first.GetProperty("expenses").GetArrayLength();
    }

    private sealed class FakeGateway : IAiGateway
    {
        public bool Configured { get; set; } = true;

        public Func<AiPrompt, string> Reply { get; set; } = _ => "{}";

        public List<AiPrompt> Prompts { get; } = [];

        public Task<bool> IsConfiguredAsync(CancellationToken cancellationToken) => Task.FromResult(Configured);

        public Task<string> CompleteAsync(AiPrompt prompt, CancellationToken cancellationToken)
        {
            Prompts.Add(prompt);
            return Task.FromResult(Reply(prompt));
        }
    }
}
