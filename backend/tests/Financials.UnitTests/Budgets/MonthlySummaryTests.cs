using Financials.Domain.Budgets;
using Shouldly;

namespace Financials.UnitTests.Budgets;

public sealed class MonthlySummaryTests
{
    private static readonly DateOnly May = new(2027, 5, 1);

    private readonly ExpenseCategory housing = ExpenseCategory.Create("Moradia");
    private readonly ExpenseCategory food = ExpenseCategory.Create("Alimentação");

    [Fact]
    public void Should_MatchTheExample_When_MonthHasIncomeAndExpenses()
    {
        var summary = Calculate(
            [Item(RecurringItemKind.Income, 10000), Item(RecurringItemKind.FixedExpense, 3500, housing), Item(RecurringItemKind.FixedExpense, 500, food)],
            [Expense(3000, food)],
            [Rate(20)]);

        summary.Income.ShouldBe(10000);
        summary.FixedExpenses.ShouldBe(4000);
        summary.VariableExpenses.ShouldBe(3000);
        summary.Balance.ShouldBe(3000);
        summary.InvestmentTarget.ShouldBe(2000);
        summary.Shortfall.ShouldBeNull();
        summary.Categories.Select(share => (share.Name, share.Total, share.Percentage))
            .ShouldBe([("Alimentação", 3500m, 50.0m), ("Moradia", 3500m, 50.0m)]);
    }

    [Fact]
    public void Should_InformShortfall_When_BalanceIsNegative()
    {
        var summary = Calculate(
            [Item(RecurringItemKind.Income, 1000), Item(RecurringItemKind.FixedExpense, 1500, housing)],
            [],
            [Rate(10)]);

        summary.Balance.ShouldBe(-500);
        summary.Shortfall.ShouldBe(600);
    }

    [Fact]
    public void Should_ReturnZeros_When_MonthIsEmpty()
    {
        var summary = Calculate([], [Expense(10, food, May.AddMonths(1))], []);

        summary.HasEntries.ShouldBeFalse();
        summary.Balance.ShouldBe(0);
        summary.InvestmentPercentage.ShouldBeNull();
        summary.InvestmentTarget.ShouldBeNull();
        summary.Categories.ShouldBeEmpty();
    }

    [Fact]
    public void Should_RoundHalfAwayFromZero_When_ValuesHaveFractions()
    {
        var summary = Calculate(
            [Item(RecurringItemKind.Income, 100.10m)],
            [Expense(1, food), Expense(2, housing)],
            [Rate(12.5m)]);

        summary.InvestmentTarget.ShouldBe(12.51m);
        summary.Categories.Select(share => share.Percentage).ShouldBe([66.7m, 33.3m]);
    }

    [Fact]
    public void Should_UseValuesOfTheMonth_When_ValueChangesLater()
    {
        var salary = Item(RecurringItemKind.Income, 5000);
        salary.SetAmount(May.AddMonths(2), 9000);

        Calculate([salary], [], []).Income.ShouldBe(5000);
    }

    private MonthlySummary Calculate(RecurringItem[] items, VariableExpense[] expenses, InvestmentRate[] rates) =>
        MonthlySummary.Calculate(May, items, expenses, [housing, food], rates);

    private static RecurringItem Item(RecurringItemKind kind, decimal value, ExpenseCategory? category = null)
    {
        var item = new RecurringItem { Kind = kind, Name = "item", CategoryId = category?.Id };
        item.SetAmount(May, value);
        return item;
    }

    private static VariableExpense Expense(decimal value, ExpenseCategory category, DateOnly? date = null) =>
        new() { Description = "expense", Value = value, Date = date ?? May, CategoryId = category.Id };

    private static InvestmentRate Rate(decimal percentage) => new() { Month = May, Percentage = percentage };
}
