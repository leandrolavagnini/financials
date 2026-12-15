namespace Financials.Domain.Budgets;

public static class Month
{
    public static DateOnly Of(DateOnly date) => new(date.Year, date.Month, 1);

    public static T? EffectiveAt<T>(IEnumerable<T> versions, DateOnly month, Func<T, DateOnly> startOf)
        where T : class =>
        versions.Where(version => startOf(version) <= Of(month)).MaxBy(startOf);
}
