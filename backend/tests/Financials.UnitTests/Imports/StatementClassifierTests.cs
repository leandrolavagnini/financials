using System.Text.Json.Nodes;
using Financials.Application.Ai;
using Financials.Application.Imports;
using Financials.Infrastructure.Imports;
using NSubstitute;
using Shouldly;

namespace Financials.UnitTests.Imports;

public sealed class StatementClassifierTests
{
    private static readonly Guid Food = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Transport = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid Others = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly CategoryOption[] Categories = [new(Food, "Alimentação"), new(Transport, "Transporte"), new(Others, "Outros")];

    private static StatementEntry Entry(string description, bool expense = true, decimal value = 123.45m) =>
        new(new DateOnly(2027, 4, 17), description, value, expense, expense ? null : "Entrada de dinheiro", null);

    private static string Reply(params (int Index, string Category, bool Expense, string Reason)[] items) =>
        new JsonObject
        {
            ["items"] = new JsonArray(items.Select(item => (JsonNode)new JsonObject
            {
                ["index"] = item.Index,
                ["categoryId"] = item.Category,
                ["isExpense"] = item.Expense,
                ["reason"] = item.Reason
            }).ToArray())
        }.ToJsonString();

    [Fact]
    public async Task Should_SendOnlyDescriptionsAndCategories_NeverDatesOrValues()
    {
        var gateway = Substitute.For<IAiGateway>();
        AiPrompt? sent = null;
        gateway.CompleteAsync(Arg.Do<AiPrompt>(prompt => sent = prompt), Arg.Any<CancellationToken>())
            .Returns(Reply((0, Food.ToString(), true, ""), (1, Transport.ToString(), true, "")));
        var entries = new[] { Entry("PADARIA CENTRO"), Entry("UBER TRIP", value: 987.65m), Entry("SALARIO", expense: false, value: 5555.55m) };

        var result = await new StatementClassifier(gateway).ClassifyAsync(entries, Categories, CancellationToken.None);

        sent!.Schema.ShouldNotBeNull();
        sent.Document.ShouldBeNull();
        sent.User.ShouldContain("0: PADARIA CENTRO");
        sent.User.ShouldContain("1: UBER TRIP");
        sent.User.ShouldContain($"{Food}: Alimentação");
        sent.User.ShouldNotContain("SALARIO");
        foreach (var secret in new[] { "2027", "04-17", "17/04", "123", "987", "5555" })
        {
            sent.User.ShouldNotContain(secret);
            sent.System.ShouldNotContain(secret);
        }

        result[0].CategoryId.ShouldBe(Food);
        result[1].CategoryId.ShouldBe(Transport);
        result[2].IsExpense.ShouldBeFalse();
        result[2].CategoryId.ShouldBeNull();
    }

    [Fact]
    public async Task Should_FallBackToOutros_When_TheCategoryIsUnknownOrMissing()
    {
        var gateway = Substitute.For<IAiGateway>();
        gateway.CompleteAsync(Arg.Any<AiPrompt>(), Arg.Any<CancellationToken>())
            .Returns(Reply((0, "99999999-9999-9999-9999-999999999999", true, ""), (1, "not-a-guid", true, "")));
        var entries = new[] { Entry("A"), Entry("B"), Entry("C") };

        var result = await new StatementClassifier(gateway).ClassifyAsync(entries, Categories, CancellationToken.None);

        result.Select(entry => entry.CategoryId).ShouldBe([Others, Others, Others]);
        result.ShouldAllBe(entry => entry.IsExpense);
    }

    [Fact]
    public async Task Should_MarkAsNotExpense_When_TheAiSaysSo()
    {
        var gateway = Substitute.For<IAiGateway>();
        gateway.CompleteAsync(Arg.Any<AiPrompt>(), Arg.Any<CancellationToken>())
            .Returns(Reply((0, Food.ToString(), false, "Pagamento da fatura"), (1, Food.ToString(), false, "")));

        var result = await new StatementClassifier(gateway)
            .ClassifyAsync([Entry("PAGTO FATURA CARTAO"), Entry("ESTORNO")], Categories, CancellationToken.None);

        result[0].IsExpense.ShouldBeFalse();
        result[0].Reason.ShouldBe("Pagamento da fatura");
        result[1].Reason.ShouldBe(PdfStatementReader.NotExpenseReason);
        result.ShouldAllBe(entry => entry.CategoryId == null);
    }

    [Fact]
    public async Task Should_UseTheFirstActiveCategory_When_OutrosIsMissing()
    {
        var gateway = Substitute.For<IAiGateway>();
        gateway.CompleteAsync(Arg.Any<AiPrompt>(), Arg.Any<CancellationToken>()).Returns(Reply());
        CategoryOption[] categories = [new(Transport, "Transporte"), new(Food, "Alimentação")];

        var result = await new StatementClassifier(gateway).ClassifyAsync([Entry("X")], categories, CancellationToken.None);

        result[0].CategoryId.ShouldBe(Food);
    }

    [Fact]
    public async Task Should_AskInBatchesOfOneHundredDescriptions()
    {
        var gateway = Substitute.For<IAiGateway>();
        var prompts = new List<AiPrompt>();
        gateway.CompleteAsync(Arg.Do<AiPrompt>(prompts.Add), Arg.Any<CancellationToken>()).Returns(Reply());
        var entries = Enumerable.Range(0, 250).Select(index => Entry($"STORE {index}")).ToArray();

        var result = await new StatementClassifier(gateway).ClassifyAsync(entries, Categories, CancellationToken.None);

        prompts.Count.ShouldBe(3);
        prompts[0].User.ShouldContain("99: STORE 99");
        prompts[0].User.ShouldNotContain("STORE 100");
        prompts[1].User.ShouldContain("0: STORE 100");
        prompts[2].User.ShouldContain("49: STORE 249");
        result.Count.ShouldBe(250);
    }

    [Fact]
    public async Task Should_SkipTheAi_When_NothingIsAnExpense()
    {
        var gateway = Substitute.For<IAiGateway>();

        var result = await new StatementClassifier(gateway)
            .ClassifyAsync([Entry("SALARIO", expense: false)], Categories, CancellationToken.None);

        await gateway.DidNotReceive().CompleteAsync(Arg.Any<AiPrompt>(), Arg.Any<CancellationToken>());
        result.Single().IsExpense.ShouldBeFalse();
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("[]")]
    public async Task Should_FailAsProviderError_When_TheReplyIsNotTheExpectedList(string reply)
    {
        var gateway = Substitute.For<IAiGateway>();
        gateway.CompleteAsync(Arg.Any<AiPrompt>(), Arg.Any<CancellationToken>()).Returns(reply);

        var failure = await Should.ThrowAsync<StatementImportException>(() =>
            new StatementClassifier(gateway).ClassifyAsync([Entry("X")], Categories, CancellationToken.None));

        failure.Failure.ShouldBe(ImportFailure.ProviderError);
    }
}
