using Financials.Application.Budgets;
using Financials.Domain.Budgets;
using Financials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Financials.Infrastructure.Budgets;

public sealed class CategoryService(ApplicationDbContext context) : ICategoryService
{
    public async Task<IReadOnlyList<Category>> ListAsync(CancellationToken cancellationToken) =>
        await context.ExpenseCategories
            .AsNoTracking()
            .OrderBy(category => category.NormalizedName)
            .Select(category => new Category(category.Id, category.Name, category.IsActive))
            .ToListAsync(cancellationToken);

    public async Task<BudgetResult<Category>> CreateAsync(string name, CancellationToken cancellationToken)
    {
        if (await IsNameTakenAsync(name, null, cancellationToken))
        {
            return new(BudgetStatus.DuplicateName);
        }

        var category = ExpenseCategory.Create(name);
        context.ExpenseCategories.Add(category);
        await context.SaveChangesAsync(cancellationToken);
        return Success(category);
    }

    public async Task<BudgetResult<Category>> UpdateAsync(
        Guid id,
        string name,
        bool isActive,
        CancellationToken cancellationToken)
    {
        var category = await context.ExpenseCategories.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (category is null)
        {
            return new(BudgetStatus.NotFound);
        }

        if (await IsNameTakenAsync(name, id, cancellationToken))
        {
            return new(BudgetStatus.DuplicateName);
        }

        category.Rename(name);
        category.IsActive = isActive;
        await context.SaveChangesAsync(cancellationToken);
        return Success(category);
    }

    private static BudgetResult<Category> Success(ExpenseCategory category) =>
        new(BudgetStatus.Success, new Category(category.Id, category.Name, category.IsActive));

    private Task<bool> IsNameTakenAsync(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        var normalized = ExpenseCategory.Normalize(name);

        return context.ExpenseCategories.AnyAsync(
            category => category.NormalizedName == normalized && category.Id != exceptId,
            cancellationToken);
    }
}
