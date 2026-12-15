using Financials.Domain.Budgets;

namespace Financials.Application.Budgets;

public interface ICategoryService
{
    Task<IReadOnlyList<Category>> ListAsync(CancellationToken cancellationToken);

    Task<BudgetResult<Category>> CreateAsync(string name, CancellationToken cancellationToken);

    Task<BudgetResult<Category>> UpdateAsync(Guid id, string name, bool isActive, CancellationToken cancellationToken);
}

public interface IRecurringItemService
{
    Task<IReadOnlyList<RecurringItemDetails>> ListAsync(
        RecurringItemKind kind,
        DateOnly month,
        CancellationToken cancellationToken);

    Task<BudgetResult<RecurringItemDetails>> CreateAsync(NewRecurringItem item, CancellationToken cancellationToken);

    Task<BudgetResult<RecurringItemDetails>> SetAmountAsync(
        RecurringItemKind kind,
        Guid id,
        DateOnly month,
        decimal value,
        CancellationToken cancellationToken);

    Task<BudgetResult<RecurringItemDetails>> SetCategoryAsync(
        Guid id,
        Guid categoryId,
        CancellationToken cancellationToken);

    Task<BudgetResult<RecurringItemDetails>> CloseAsync(
        RecurringItemKind kind,
        Guid id,
        DateOnly month,
        CancellationToken cancellationToken);
}

public interface IInvestmentRateService
{
    Task<InvestmentRates> GetAsync(DateOnly month, CancellationToken cancellationToken);

    Task SetAsync(DateOnly month, decimal percentage, CancellationToken cancellationToken);
}
