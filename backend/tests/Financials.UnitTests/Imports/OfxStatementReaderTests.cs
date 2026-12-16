using System.Text;
using Financials.Application.Imports;
using Financials.Infrastructure.Imports;
using Shouldly;

namespace Financials.UnitTests.Imports;

public sealed class OfxStatementReaderTests
{
    private const string SgmlV1 = """
        OFXHEADER:100
        DATA:OFXSGML
        VERSION:102
        SECURITY:NONE
        ENCODING:USASCII
        CHARSET:1252
        COMPRESSION:NONE
        OLDFILEUID:NONE
        NEWFILEUID:NONE

        <OFX>
        <BANKMSGSRSV1><STMTTRNRS><STMTRS>
        <BANKTRANLIST>
        <DTSTART>20270401
        <DTEND>20270430
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20270405120000[-3:BRT]
        <TRNAMT>-45.90
        <FITID>1
        <MEMO>SUPERMERCADO São João
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>CREDIT
        <DTPOSTED>20270410
        <TRNAMT>3500.00
        <FITID>2
        <MEMO>SALARIO EMPRESA
        </STMTTRN>
        </BANKTRANLIST>
        </STMTRS></STMTTRNRS></BANKMSGSRSV1>
        </OFX>
        """;

    private const string XmlV2 = """
        <?xml version="1.0" encoding="UTF-8"?>
        <?OFX OFXHEADER="200" VERSION="211" SECURITY="NONE" OLDFILEUID="NONE" NEWFILEUID="NONE"?>
        <OFX><CREDITCARDMSGSRSV1><CCSTMTTRNRS><CCSTMTRS><BANKTRANLIST>
        <STMTTRN><TRNTYPE>DEBIT</TRNTYPE><DTPOSTED>20270502</DTPOSTED><TRNAMT>-12,50</TRNAMT><FITID>a</FITID><NAME>PADARIA</NAME><MEMO>PADARIA</MEMO></STMTTRN>
        <STMTTRN><TRNTYPE>DEBIT</TRNTYPE><DTPOSTED>20270503</DTPOSTED><TRNAMT>-1234.56</TRNAMT><FITID>b</FITID><NAME>LOJA</NAME><MEMO>Compra &amp; frete</MEMO></STMTTRN>
        </BANKTRANLIST></CCSTMTRS></CCSTMTTRNRS></CREDITCARDMSGSRSV1></OFX>
        """;

    [Fact]
    public void Should_ReadDebitsAsExpensesAndCreditsAsIncome_When_FileIsSgmlV1InLatin1()
    {
        var content = Encoding.Latin1.GetBytes(SgmlV1.Replace("\\u00e3", "ã"));

        var result = OfxStatementReader.Read(content);

        result.Omitted.ShouldBe(0);
        result.Entries.Count.ShouldBe(2);
        var expense = result.Entries[0];
        expense.Date.ShouldBe(new DateOnly(2027, 4, 5));
        expense.Description.ShouldBe("SUPERMERCADO São João");
        expense.Value.ShouldBe(45.90m);
        expense.IsExpense.ShouldBeTrue();
        var income = result.Entries[1];
        income.Value.ShouldBe(3500m);
        income.IsExpense.ShouldBeFalse();
        income.Reason.ShouldBe(OfxStatementReader.IncomeReason);
    }

    [Fact]
    public void Should_ReadXmlV2InUtf8_WithCommaDecimalsEntitiesAndNameAndMemo()
    {
        var result = OfxStatementReader.Read(Encoding.UTF8.GetBytes(XmlV2));

        result.Entries.Select(entry => entry.Description).ShouldBe(["PADARIA", "LOJA - Compra & frete"]);
        result.Entries.Select(entry => entry.Value).ShouldBe([12.50m, 1234.56m]);
        result.Entries.ShouldAllBe(entry => entry.IsExpense);
    }

    [Fact]
    public void Should_OmitAndCountEntries_When_DateOrAmountIsMissingOrZero()
    {
        const string text = """
            <OFX><BANKTRANLIST>
            <STMTTRN><DTPOSTED>20270401<TRNAMT>-10.00<MEMO>OK</STMTTRN>
            <STMTTRN><DTPOSTED>sem-data<TRNAMT>-10.00<MEMO>SEM DATA</STMTTRN>
            <STMTTRN><DTPOSTED>20270402<TRNAMT>abc<MEMO>SEM VALOR</STMTTRN>
            <STMTTRN><DTPOSTED>20270403<TRNAMT>0.00<MEMO>ZERO</STMTTRN>
            </BANKTRANLIST></OFX>
            """;

        var result = OfxStatementReader.Read(Encoding.UTF8.GetBytes(text));

        result.Entries.Select(entry => entry.Description).ShouldBe(["OK"]);
        result.Omitted.ShouldBe(3);
    }

    [Fact]
    public void Should_NameTheEntry_When_ItHasNoDescription()
    {
        const string text = "<OFX><STMTTRN><DTPOSTED>20270401<TRNAMT>-5.00</STMTTRN></OFX>";

        var result = OfxStatementReader.Read(Encoding.UTF8.GetBytes(text));

        result.Entries.Single().Description.ShouldBe(StatementText.UnnamedEntry);
    }

    [Fact]
    public void Should_ReadEntriesWithoutClosingTags_When_SgmlOmitsThem()
    {
        const string text = """
            <OFX><BANKTRANLIST>
            <STMTTRN><DTPOSTED>20270401<TRNAMT>-1.00<MEMO>A
            <STMTTRN><DTPOSTED>20270402<TRNAMT>-2.00<MEMO>B
            </BANKTRANLIST></OFX>
            """;

        var result = OfxStatementReader.Read(Encoding.UTF8.GetBytes(text));

        result.Entries.Select(entry => entry.Description).ShouldBe(["A", "B"]);
    }

    [Theory]
    [InlineData("not an ofx file")]
    [InlineData("<OFX><BANKTRANLIST></BANKTRANLIST></OFX>")]
    [InlineData("")]
    public void Should_FailAsUnreadable_When_ThereAreNoTransactions(string text)
    {
        var failure = Should.Throw<StatementImportException>(() => OfxStatementReader.Read(Encoding.UTF8.GetBytes(text)));

        failure.Failure.ShouldBe(ImportFailure.UnreadableFile);
    }
}
