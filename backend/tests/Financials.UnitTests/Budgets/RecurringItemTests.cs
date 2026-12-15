using Financials.Domain.Budgets;
using Shouldly;

namespace Financials.UnitTests.Budgets;

public sealed class RecurringItemTests
{
    private static readonly DateOnly January = new(2027, 1, 1);
    private static readonly DateOnly March = new(2027, 3, 1);
    private static readonly DateOnly May = new(2027, 5, 1);

    [Fact]
    public void Should_UseLatestStartedVersion_When_MonthIsBetweenVersions()
    {
        var item = Salary();
        item.SetAmount(May, 5500);

        item.VersionAt(March)!.Value.ShouldBe(5000);
        item.VersionAt(May.AddDays(20))!.Value.ShouldBe(5500);
        item.VersionAt(May.AddYears(1))!.Value.ShouldBe(5500);
    }

    [Fact]
    public void Should_NotCount_When_MonthIsBeforeTheFirstVersion()
    {
        Salary().VersionAt(January.AddMonths(-1)).ShouldBeNull();
    }

    [Fact]
    public void Should_Replace_When_MonthAlreadyHasAValue()
    {
        var item = Salary();

        item.SetAmount(January.AddDays(14), 5050);

        item.Amounts.ShouldHaveSingleItem().Value.ShouldBe(5050);
    }

    [Fact]
    public void Should_ApplyUntilNextVersion_When_ValueIsRetroactive()
    {
        var item = Salary();
        item.SetAmount(May, 5500);

        item.SetAmount(March, 5200);

        item.VersionAt(January)!.Value.ShouldBe(5000);
        item.VersionAt(March.AddMonths(1))!.Value.ShouldBe(5200);
        item.VersionAt(May)!.Value.ShouldBe(5500);
    }

    [Fact]
    public void Should_StopCounting_When_Closed()
    {
        var item = Salary();

        item.Close(May);

        item.VersionAt(May.AddMonths(-1))!.Value.ShouldBe(5000);
        item.VersionAt(May).ShouldBeNull();
        item.Amounts.ShouldHaveSingleItem();
        Should.Throw<InvalidOperationException>(() => item.SetAmount(May, 6000));
    }

    [Fact]
    public void Should_NeverCount_When_ClosedInItsFirstMonth()
    {
        var item = Salary();

        item.Close(January);

        item.VersionAt(January).ShouldBeNull();
        item.VersionAt(May).ShouldBeNull();
    }

    private static RecurringItem Salary()
    {
        var item = new RecurringItem { Kind = RecurringItemKind.Income, Name = "Salário" };
        item.SetAmount(January, 5000);
        return item;
    }
}
