using System.Text;
using Financials.Application.Ai;
using Financials.Application.Imports;
using Financials.Infrastructure.Imports;
using NSubstitute;
using Shouldly;

namespace Financials.UnitTests.Imports;

public sealed class CsvStatementTests
{
    private const string Brazilian = """"
        Extrato Conta Corrente
        Periodo;01/04/2027 a 30/04/2027
        Data;Historico;Valor
        05/04/2027;"SUPERMERCADO; CENTRO";-1.234,56
        06/04/2027;PIX RECEBIDO;3.500,00
        07/04/2027;"CAFE ""DO ZE""";-8,90
        ;SEM DATA;-5,00
        08/04/2027;SEM VALOR;
        """";

    private const string International = "date,description,amount\n2027-05-01,Coffee,-3.50\n2027-05-02 10:30:00,Books,-1234.00\n2027-05-03,Refund,12.25\n";

    private const string CardStyle = "Data,Descricao,Valor\n2027-05-01,Uber *Trip,23.90\n2027-05-02,Pagamento recebido,-500.00\n";

    [Fact]
    public void Should_ReadBrazilianCsv_WithPreambleQuotesAndDecimalComma()
    {
        var table = CsvStatementReader.Parse(Encoding.UTF8.GetBytes(Brazilian));
        var mapping = new CsvMapping(3, 0, 1, 2, true, "DMY", ',');

        var result = CsvStatementReader.Read(table, mapping);

        table.Delimiter.ShouldBe(';');
        result.Entries.Select(entry => entry.Description)
            .ShouldBe(["SUPERMERCADO; CENTRO", "PIX RECEBIDO", "CAFE \"DO ZE\""]);
        result.Entries.Select(entry => entry.Value).ShouldBe([1234.56m, 3500m, 8.90m]);
        result.Entries.Select(entry => entry.IsExpense).ShouldBe([true, false, true]);
        result.Entries[0].Date.ShouldBe(new DateOnly(2027, 4, 5));
        result.Entries[1].Reason.ShouldBe(CsvStatementReader.IncomeReason);
        result.Omitted.ShouldBe(2);
    }

    [Fact]
    public void Should_ReadInternationalCsv_WithIsoDatesAndDecimalDot()
    {
        var table = CsvStatementReader.Parse(Encoding.UTF8.GetBytes(International));

        var result = CsvStatementReader.Read(table, new CsvMapping(1, 0, 1, 2, true, "YMD", '.'));

        table.Delimiter.ShouldBe(',');
        result.Entries.Select(entry => entry.Date).ShouldBe(
            [new DateOnly(2027, 5, 1), new DateOnly(2027, 5, 2), new DateOnly(2027, 5, 3)]);
        result.Entries.Select(entry => entry.Value).ShouldBe([3.50m, 1234m, 12.25m]);
        result.Entries.Select(entry => entry.IsExpense).ShouldBe([true, true, false]);
    }

    [Fact]
    public void Should_TreatPositiveAmountsAsExpenses_When_TheFileUsesCardConvention()
    {
        var table = CsvStatementReader.Parse(Encoding.UTF8.GetBytes(CardStyle));

        var result = CsvStatementReader.Read(table, new CsvMapping(1, 0, 1, 2, false, "YMD", '.'));

        result.Entries.Select(entry => entry.IsExpense).ShouldBe([true, false]);
        result.Entries[1].Reason.ShouldBe(CsvStatementReader.RefundReason);
        result.Entries[1].Value.ShouldBe(500m);
    }

    [Fact]
    public void Should_ReadLatin1WithBom_AndMonthFirstDates()
    {
        var text = "Date;Memo;Amount\n03/25/2027;Café;-4.00\n";
        var table = CsvStatementReader.Parse(Encoding.Latin1.GetBytes(text));

        var result = CsvStatementReader.Read(table, new CsvMapping(1, 0, 1, 2, true, "MDY", '.'));

        result.Entries.Single().Description.ShouldBe("Café");
        result.Entries.Single().Date.ShouldBe(new DateOnly(2027, 3, 25));
        var bom = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(International)).ToArray();
        CsvStatementReader.Parse(bom).Rows[0][0].ShouldBe("date");
    }

    [Theory]
    [InlineData("-1.234,56", ',', -1234.56)]
    [InlineData("R$ 1.234,56", ',', 1234.56)]
    [InlineData("(12,30)", ',', -12.30)]
    [InlineData("12,30-", ',', -12.30)]
    [InlineData("1,234.56", '.', 1234.56)]
    [InlineData("1.234", ',', 1234)]
    [InlineData("1,234", '.', 1234)]
    [InlineData("7", ',', 7)]
    public void Should_ParseAmountsByTheGivenDecimalSeparator(string text, char separator, double expected)
    {
        StatementText.TryParseAmount(text, separator, out var amount).ShouldBeTrue();

        amount.ShouldBe((decimal)expected);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("1.2.3,4,5")]
    public void Should_RejectAmountsThatAreNotNumbers(string text)
    {
        StatementText.TryParseAmount(text, ',', out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("31/02/2027")]
    [InlineData("2027-13-01")]
    [InlineData("hoje")]
    [InlineData("")]
    public void Should_RejectInvalidDates(string text)
    {
        CsvStatementReader.TryDate(text, "DMY", out _).ShouldBeFalse();
    }

    [Fact]
    public void Should_FailAsUnreadable_When_NoRowCanBeRead()
    {
        var table = CsvStatementReader.Parse(Encoding.UTF8.GetBytes("a;b;c\nx;y;z\n"));

        Should.Throw<StatementImportException>(() =>
                CsvStatementReader.Read(table, new CsvMapping(1, 0, 1, 2, true, "DMY", ',')))
            .Failure.ShouldBe(ImportFailure.UnreadableFile);
        Should.Throw<StatementImportException>(() => CsvStatementReader.Parse(Encoding.UTF8.GetBytes("only one line")))
            .Failure.ShouldBe(ImportFailure.UnreadableFile);
    }

    [Fact]
    public async Task Should_SendOnlyTheFirstRowsToTheAi_AndReadTheMapping()
    {
        var rows = string.Join('\n', Enumerable.Range(1, 30).Select(i => $"{i:00}/04/2027;SECRET-ROW-{i};-{i},00"));
        var table = CsvStatementReader.Parse(Encoding.UTF8.GetBytes($"Data;Historico;Valor\n{rows}\n"));
        var gateway = Substitute.For<IAiGateway>();
        AiPrompt? sent = null;
        gateway.CompleteAsync(Arg.Do<AiPrompt>(prompt => sent = prompt), Arg.Any<CancellationToken>())
            .Returns("""{"firstDataRow":1,"dateColumn":0,"descriptionColumn":1,"valueColumn":2,"expensesAreNegative":true,"dateOrder":"DMY","decimalSeparator":","}""");

        var mapping = await new CsvColumnMapper(gateway).MapAsync(table, CancellationToken.None);

        mapping.ShouldBe(new CsvMapping(1, 0, 1, 2, true, "DMY", ','));
        sent!.Schema.ShouldNotBeNull();
        sent.Document.ShouldBeNull();
        sent.User.ShouldContain("Data | Historico | Valor");
        sent.User.ShouldContain("SECRET-ROW-7");
        sent.User.ShouldNotContain("SECRET-ROW-8");
        sent.User.ShouldNotContain("SECRET-ROW-30");
    }

    [Theory]
    [InlineData("""{"firstDataRow":1,"dateColumn":0,"descriptionColumn":0,"valueColumn":2,"expensesAreNegative":true,"dateOrder":"DMY","decimalSeparator":","}""")]
    [InlineData("""{"firstDataRow":1,"dateColumn":0,"descriptionColumn":1,"valueColumn":9,"expensesAreNegative":true,"dateOrder":"DMY","decimalSeparator":","}""")]
    [InlineData("""{"firstDataRow":99,"dateColumn":0,"descriptionColumn":1,"valueColumn":2,"expensesAreNegative":true,"dateOrder":"DMY","decimalSeparator":","}""")]
    [InlineData("""{"firstDataRow":1,"dateColumn":0,"descriptionColumn":1,"valueColumn":2,"expensesAreNegative":true,"dateOrder":"XYZ","decimalSeparator":","}""")]
    [InlineData("""{"firstDataRow":1}""")]
    [InlineData("not json")]
    public async Task Should_FailAsUnreadable_When_TheAiMappingIsInvalid(string reply)
    {
        var table = CsvStatementReader.Parse(Encoding.UTF8.GetBytes("Data;Historico;Valor\n01/04/2027;A;-1,00\n"));
        var gateway = Substitute.For<IAiGateway>();
        gateway.CompleteAsync(Arg.Any<AiPrompt>(), Arg.Any<CancellationToken>()).Returns(reply);

        var failure = await Should.ThrowAsync<StatementImportException>(() =>
            new CsvColumnMapper(gateway).MapAsync(table, CancellationToken.None));

        failure.Failure.ShouldBe(ImportFailure.UnreadableFile);
    }
}
