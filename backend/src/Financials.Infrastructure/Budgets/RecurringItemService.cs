using Financials.Application.Budgets;
using Financials.Domain.Budgets;
using Financials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Financials.Infrastructure.Budgets;

public sealed class RecurringItemService(ApplicationDbContext context, TimeProvider timeProvider) : IRecurringItemService
{
    public async Task<IReadOnlyList<RecurringItemDetails>> ListAsync(
        RecurringItemKind kind,
        DateOnly month,
        CancellationToken cancellationToken)
    {
        var items = await context.RecurringItems
            .AsNoTracking()
            .Include(item => item.Amounts)
            .Where(item => item.Kind == kind)
            .ToListAsync(cancellationToken);

        return items
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(item => Describe(item, month))
            .ToList();
    }

    public async Task<BudgetResult<RecurringItemDetails>> CreateAsync(
        NewRecurringItem item,
        CancellationToken cancellationToken)
    {
        if (item.CategoryId is { } categoryId && !await IsActiveCategoryAsync(categoryId, cancellationToken))
        {
            return new(BudgetStatus.InactiveCategory);
        }

        var entity = new RecurringItem { Kind = item.Kind, Name = item.Name.Trim(), CategoryId = item.CategoryId };
        entity.SetAmount(item.Month, item.Value);
        context.RecurringItems.Add(entity);
        await context.SaveChangesAsync(cancellationToken);
        return Success(entity, item.Month);
    }

    public async Task<BudgetResult<RecurringItemDetails>> SetAmountAsync(
        RecurringItemKind kind,
        Guid id,
        DateOnly month,
        decimal value,
        CancellationToken cancellationToken)
    {
        var item = await FindAsync(kind, id, cancellationToken);

        if (item is null)
        {
            return new(BudgetStatus.NotFound);
        }

        if (item.IsClosed)
        {
            return new(BudgetStatus.ClosedItem);
        }

        item.SetAmount(month, value);
        await context.SaveChangesAsync(cancellationToken);
        return Success(item, month);
    }

    public async Task<BudgetResult<RecurringItemDetails>> SetCategoryAsync(
        Guid id,
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        var item = await FindAsync(RecurringItemKind.FixedExpense, id, cancellationToken);

        if (item is null)
        {
            return new(BudgetStatus.NotFound);
        }

        if (item.CategoryId != categoryId && !await IsActiveCategoryAsync(categoryId, cancellationToken))
        {
            return new(BudgetStatus.InactiveCategory);
        }

        item.CategoryId = categoryId;
        await context.SaveChangesAsync(cancellationToken);
        return Success(item, DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime));
    }

    public async Task<BudgetResult<RecurringItemDetails>> CloseAsync(
        RecurringItemKind kind,
        Guid id,
        DateOnly month,
        CancellationToken cancellationToken)
    {
        var item = await FindAsync(kind, id, cancellationToken);

        if (item is null)
        {
            return new(BudgetStatus.NotFound);
        }

        if (item.IsClosed)
        {
            return new(BudgetStatus.ClosedItem);
        }

        item.Close(month);
        await context.SaveChangesAsync(cancellationToken);
        return Success(item, month);
    }

    private static BudgetResult<RecurringItemDetails> Success(RecurringItem item, DateOnly month) =>
        new(BudgetStatus.Success, Describe(item, month));

    private static RecurringItemDetails Describe(RecurringItem item, DateOnly month) => new(
        item.Id,
        item.Name,
        item.CategoryId,
        item.ClosedFrom,
        item.VersionAt(month)?.Value,
        item.Amounts
            .OrderBy(amount => amount.Month)
            .Select(amount => new AmountVersion(amount.Month, amount.Value))
            .ToList());

    private Task<RecurringItem?> FindAsync(RecurringItemKind kind, Guid id, CancellationToken cancellationToken) =>
        context.RecurringItems
            .Include(item => item.Amounts)
            .SingleOrDefaultAsync(item => item.Id == id && item.Kind == kind, cancellationToken);

    private Task<bool> IsActiveCategoryAsync(Guid categoryId, CancellationToken cancellationToken) =>
        context.ExpenseCategories.AnyAsync(
            category => category.Id == categoryId && category.IsActive,
            cancellationToken);
}
