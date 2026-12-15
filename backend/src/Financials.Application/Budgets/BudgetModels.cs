using Financials.Domain.Budgets;

namespace Financials.Application.Budgets;

public enum BudgetStatus
{
    Success,
    NotFound,
    DuplicateName,
    InactiveCategory,
    ClosedItem
}

public sealed record BudgetResult<T>(BudgetStatus Status, T? Value = default);

public sealed record Category(Guid Id, string Name, bool IsActive);

public sealed record AmountVersion(DateOnly Month, decimal Value);

public sealed record RecurringItemDetails(
    Guid Id,
    string Name,
    Guid? CategoryId,
    DateOnly? ClosedFrom,
    decimal? CurrentValue,
    IReadOnlyList<AmountVersion> Versions);

public sealed record NewRecurringItem(
    RecurringItemKind Kind,
    string Name,
    Guid? CategoryId,
    decimal Value,
    DateOnly Month);

public sealed record RateVersion(DateOnly Month, decimal Percentage);

public sealed record InvestmentRates(decimal? Current, IReadOnlyList<RateVersion> Versions);
