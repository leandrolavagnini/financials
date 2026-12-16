using Financials.Application.Imports;
using Financials.Infrastructure.Imports;
using Shouldly;

namespace Financials.UnitTests.Imports;

public sealed class ImportKeyTests
{
    private static readonly DateOnly Day = new(2027, 4, 17);

    private static StatementEntry Expense(string description, decimal value = 10m, DateOnly? date = null) =>
        new(date ?? Day, description, value, true, null, null);

    [Fact]
    public void Should_IgnoreCaseAccentsAndSpaces_ButNotDateOrValue()
    {
        var key = ImportKey.Compute(Day, 10m, "Padaria São João");

        ImportKey.Compute(Day, 10.00m, "  PADARIA   SAO   JOAO ").ShouldBe(key);
        ImportKey.Compute(Day, -10m, "padaria sao joao").ShouldBe(key);
        ImportKey.Compute(Day.AddDays(1), 10m, "Padaria São João").ShouldNotBe(key);
        ImportKey.Compute(Day, 10.01m, "Padaria São João").ShouldNotBe(key);
        ImportKey.Compute(Day, 10m, "Padaria Sao Joaquim").ShouldNotBe(key);
        key.Length.ShouldBe(Financials.Domain.Budgets.VariableExpense.ImportKeyLength);
    }

    [Fact]
    public void Should_MarkEverythingAsDuplicate_When_TheSameFileIsSentAgain()
    {
        var entries = new[] { Expense("A"), Expense("B", 20m) };
        var existing = entries.ToDictionary(entry => ImportKey.Compute(entry.Date, entry.Value, entry.Description), _ => 1);

        var preview = ImportKey.Mark(entries, existing);

        preview.ShouldAllBe(entry => entry.Status == PreviewStatus.Duplicate);
    }

    [Fact]
    public void Should_MarkEverythingAsNew_When_NothingWasImported()
    {
        var preview = ImportKey.Mark([Expense("A"), Expense("B")], new Dictionary<string, int>());

        preview.ShouldAllBe(entry => entry.Status == PreviewStatus.New);
    }

    [Theory]
    [InlineData(0, new[] { PreviewStatus.New, PreviewStatus.New })]
    [InlineData(1, new[] { PreviewStatus.Duplicate, PreviewStatus.New })]
    [InlineData(2, new[] { PreviewStatus.Duplicate, PreviewStatus.Duplicate })]
    [InlineData(5, new[] { PreviewStatus.Duplicate, PreviewStatus.Duplicate })]
    public void Should_KeepIdenticalPurchasesImportable_UntilAsManyWereImportedAsTheFileHas(
        int alreadyImported,
        PreviewStatus[] expected)
    {
        var coffee = Expense("CAFE", 5m);
        var existing = new Dictionary<string, int> { [ImportKey.Compute(coffee.Date, coffee.Value, coffee.Description)] = alreadyImported };

        var preview = ImportKey.Mark([coffee, coffee], existing);

        preview.Select(entry => entry.Status).ToArray().ShouldBe(expected);
    }

    [Fact]
    public void Should_KeepNonExpensesOutOfTheDuplicateCheck_WithTheirReason()
    {
        var income = new StatementEntry(Day, "SALARIO", 3000m, false, "Entrada de dinheiro", null);
        var existing = new Dictionary<string, int> { [ImportKey.Compute(Day, 3000m, "SALARIO")] = 1 };

        var preview = ImportKey.Mark([income], existing);

        preview.Single().Status.ShouldBe(PreviewStatus.NotExpense);
        preview.Single().Reason.ShouldBe("Entrada de dinheiro");
        preview.Single().CategoryId.ShouldBeNull();
    }

    [Fact]
    public void Should_CarryTheSuggestedCategory_ForExpenses()
    {
        var category = Guid.NewGuid();
        var entry = Expense("A") with { CategoryId = category };

        ImportKey.Mark([entry], new Dictionary<string, int>()).Single().CategoryId.ShouldBe(category);
    }
}
