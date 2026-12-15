using Financials.Domain.Common;

namespace Financials.Domain.Budgets;

public enum RecurringItemKind
{
    Income,
    FixedExpense
}

public sealed class RecurringItem : BasicEntity, IGroupOwned
{
    public const int NameMaxLength = 100;

    public Guid GroupId { get; set; }

    public required RecurringItemKind Kind { get; init; }

    public required string Name { get; init; }

    public Guid? CategoryId { get; set; }

    public DateOnly? ClosedFrom { get; private set; }

    public List<RecurringAmount> Amounts { get; } = [];

    public bool IsClosed => ClosedFrom is not null;

    public RecurringAmount? VersionAt(DateOnly month) =>
        ClosedFrom is { } closedFrom && Month.Of(month) >= closedFrom
            ? null
            : Month.EffectiveAt(Amounts, month, amount => amount.Month);

    public void SetAmount(DateOnly month, decimal value)
    {
        if (IsClosed)
        {
            throw new InvalidOperationException("A closed item cannot receive new amounts.");
        }

        var start = Month.Of(month);

        if (Amounts.SingleOrDefault(amount => amount.Month == start) is { } existing)
        {
            existing.Value = value;
            return;
        }

        Amounts.Add(new RecurringAmount { Month = start, Value = value });
    }

    public void Close(DateOnly month) => ClosedFrom = Month.Of(month);
}

public sealed class RecurringAmount : BasicEntity, IGroupOwned
{
    public Guid GroupId { get; set; }

    public Guid ItemId { get; init; }

    public required DateOnly Month { get; init; }

    public required decimal Value { get; set; }
}
