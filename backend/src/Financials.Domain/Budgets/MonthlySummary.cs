namespace Financials.Domain.Budgets;

public sealed record CategoryShare(Guid CategoryId, string Name, int Slot, decimal Total, decimal Percentage);

public sealed record MonthlySummary(
    decimal Income,
    decimal FixedExpenses,
    decimal VariableExpenses,
    decimal Balance,
    decimal? InvestmentPercentage,
    decimal? InvestmentTarget,
    decimal? Shortfall,
    bool HasEntries,
    IReadOnlyList<CategoryShare> Categories)
{
    public static MonthlySummary Calculate(
        DateOnly month,
        IReadOnlyCollection<RecurringItem> items,
        IReadOnlyCollection<VariableExpense> expenses,
        IReadOnlyCollection<ExpenseCategory> categories,
        IReadOnlyCollection<InvestmentRate> rates)
    {
        var start = Month.Of(month);
        var current = items
            .Select(item => (Item: item, item.VersionAt(start)?.Value))
            .Where(entry => entry.Value is not null)
            .Select(entry => (entry.Item.Kind, entry.Item.CategoryId, Value: entry.Value!.Value))
            .ToList();
        var variable = expenses.Where(expense => Month.Of(expense.Date) == start).ToList();

        var income = current.Where(entry => entry.Kind == RecurringItemKind.Income).Sum(entry => entry.Value);
        var fixedEntries = current.Where(entry => entry.Kind == RecurringItemKind.FixedExpense).ToList();
        var fixedTotal = fixedEntries.Sum(entry => entry.Value);
        var variableTotal = variable.Sum(expense => expense.Value);
        var balance = income - fixedTotal - variableTotal;

        var percentage = Month.EffectiveAt(rates, start, rate => rate.Month)?.Percentage;
        decimal? target = percentage is null ? null : Round(income * percentage.Value / 100, 2);
        decimal? shortfall = target > 0 && balance < target ? target - balance : null;

        var spent = fixedEntries
            .Select(entry => (CategoryId: entry.CategoryId!.Value, entry.Value))
            .Concat(variable.Select(expense => (expense.CategoryId, expense.Value)))
            .GroupBy(entry => entry.CategoryId)
            .ToDictionary(group => group.Key, group => group.Sum(entry => entry.Value));
        var total = fixedTotal + variableTotal;
        var shares = categories
            .OrderBy(category => category.CreatedAt)
            .ThenBy(category => category.Id)
            .Select((category, slot) => (Category: category, Slot: slot))
            .Where(entry => spent.ContainsKey(entry.Category.Id))
            .Select(entry => new CategoryShare(
                entry.Category.Id,
                entry.Category.Name,
                entry.Slot,
                spent[entry.Category.Id],
                Round(spent[entry.Category.Id] * 100 / total, 1)))
            .OrderByDescending(share => share.Total)
            .ThenBy(share => share.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new MonthlySummary(
            income,
            fixedTotal,
            variableTotal,
            balance,
            percentage,
            target,
            shortfall,
            current.Count > 0 || variable.Count > 0,
            shares);
    }

    private static decimal Round(decimal value, int decimals) =>
        Math.Round(value, decimals, MidpointRounding.AwayFromZero);
}
