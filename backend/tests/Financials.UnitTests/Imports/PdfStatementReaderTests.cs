using Financials.Application.Ai;
using Financials.Application.Imports;
using Financials.Infrastructure.Imports;
using NSubstitute;
using Shouldly;

namespace Financials.UnitTests.Imports;

public sealed class PdfStatementReaderTests
{
    private static readonly Guid Food = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Others = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly CategoryOption[] Categories = [new(Food, "Alimentação"), new(Others, "Outros")];

    [Fact]
    public async Task Should_SendThePdfSchemaAndCategories_AndReadTheEntries()
    {
        var gateway = Substitute.For<IAiGateway>();
        AiPrompt? sent = null;
        gateway.CompleteAsync(Arg.Do<AiPrompt>(prompt => sent = prompt), Arg.Any<CancellationToken>()).Returns($$"""
            {"periodEndYear":2027,"periodEndMonth":5,"entries":[
              {"day":10,"month":5,"year":2027,"description":"  MERCADO   BOM  ","amount":250.5,"isExpense":true,"reason":"","categoryId":"{{Food}}"},
              {"day":15,"month":5,"year":2027,"description":"PAGAMENTO RECEBIDO","amount":1000,"isExpense":false,"reason":"Pagamento da fatura","categoryId":""}
            ]}
            """);
        var pdf = "%PDF-1.7"u8.ToArray();

        var result = await new PdfStatementReader(gateway).ReadAsync(pdf, Categories, CancellationToken.None);

        sent!.Document!.Content.ShouldBe(pdf);
        sent.Document.MediaType.ShouldBe("application/pdf");
        sent.Schema!.Name.ShouldBe("statement_entries");
        sent.User.ShouldContain($"{Food}: Alimentação");
        sent.User.ShouldContain($"{Others}: Outros");
        result.Omitted.ShouldBe(0);
        result.Entries[0].ShouldBe(new StatementEntry(new DateOnly(2027, 5, 10), "MERCADO BOM", 250.5m, true, null, Food));
        result.Entries[1].IsExpense.ShouldBeFalse();
        result.Entries[1].Reason.ShouldBe("Pagamento da fatura");
        result.Entries[1].CategoryId.ShouldBeNull();
    }

    [Fact]
    public void Should_InferTheYearFromThePeriod_When_TheDocumentPrintsOnlyDayAndMonth()
    {
        const string reply = """
            {"periodEndYear":2027,"periodEndMonth":1,"entries":[
              {"day":28,"month":12,"year":null,"description":"A","amount":10,"isExpense":true,"reason":"","categoryId":""},
              {"day":3,"month":1,"year":null,"description":"B","amount":20,"isExpense":true,"reason":"","categoryId":""}
            ]}
            """;

        var result = PdfStatementReader.Parse(reply, Categories);

        result.Entries.Select(entry => entry.Date).ShouldBe([new DateOnly(2026, 12, 28), new DateOnly(2027, 1, 3)]);
    }

    [Fact]
    public void Should_OmitAndCountEntries_When_TheyAreInvalid()
    {
        const string reply = """
            {"periodEndYear":null,"periodEndMonth":null,"entries":[
              {"day":10,"month":5,"year":2027,"description":"OK","amount":10,"isExpense":true,"reason":"","categoryId":""},
              {"day":10,"month":5,"year":null,"description":"NO YEAR AND NO PERIOD","amount":10,"isExpense":true,"reason":"","categoryId":""},
              {"day":31,"month":2,"year":2027,"description":"IMPOSSIBLE DATE","amount":10,"isExpense":true,"reason":"","categoryId":""},
              {"day":10,"month":5,"year":2027,"description":"ZERO","amount":0,"isExpense":true,"reason":"","categoryId":""},
              {"day":10,"month":5,"year":2027,"description":"TEXT AMOUNT","amount":"dez","isExpense":true,"reason":"","categoryId":""},
              {"description":"EMPTY"}
            ]}
            """;

        var result = PdfStatementReader.Parse(reply, Categories);

        result.Entries.Select(entry => entry.Description).ShouldBe(["OK"]);
        result.Omitted.ShouldBe(5);
    }

    [Fact]
    public void Should_UseAbsoluteValues_AndIgnoreUnknownCategories()
    {
        const string reply = """
            {"periodEndYear":2027,"periodEndMonth":5,"entries":[
              {"day":10,"month":5,"year":2027,"description":"X","amount":-30.25,"isExpense":true,"reason":"","categoryId":"99999999-9999-9999-9999-999999999999"},
              {"day":10,"month":5,"year":2027,"description":"Y","amount":5,"isExpense":true,"reason":"","categoryId":"not-a-guid"},
              {"day":10,"month":5,"year":2027,"description":"","amount":5,"isExpense":false,"reason":"","categoryId":""}
            ]}
            """;

        var result = PdfStatementReader.Parse(reply, Categories);

        result.Entries[0].Value.ShouldBe(30.25m);
        result.Entries[0].CategoryId.ShouldBeNull();
        result.Entries[1].CategoryId.ShouldBeNull();
        result.Entries[2].Description.ShouldBe(StatementText.UnnamedEntry);
        result.Entries[2].Reason.ShouldBe(PdfStatementReader.NotExpenseReason);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"entries":"x"}""")]
    [InlineData("[]")]
    public void Should_FailAsProviderError_When_TheReplyHasNoEntriesList(string reply)
    {
        Should.Throw<StatementImportException>(() => PdfStatementReader.Parse(reply, Categories))
            .Failure.ShouldBe(ImportFailure.ProviderError);
    }

    [Fact]
    public void Should_FailAsUnreadable_When_TheDocumentHasNoTransactions()
    {
        Should.Throw<StatementImportException>(() =>
                PdfStatementReader.Parse("""{"periodEndYear":null,"periodEndMonth":null,"entries":[]}""", Categories))
            .Failure.ShouldBe(ImportFailure.UnreadableFile);
    }
}
