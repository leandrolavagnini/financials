using Financials.Application.Budgets;
using Financials.Domain.Budgets;
using Financials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Financials.Infrastructure.Budgets;

public sealed class VariableExpenseService(ApplicationDbContext context) : IVariableExpenseService
{
    public async Task<MonthlyExpenses> ListAsync(DateOnly month, CancellationToken cancellationToken)
    {
        var start = Month.Of(month);
        var end = start.AddMonths(1);
        var expenses = await context.VariableExpenses
            .AsNoTracking()
            .Where(expense => expense.Date >= start && expense.Date < end)
            .OrderByDescending(expense => expense.Date)
            .ThenByDescending(expense => expense.Id)
            .ToListAsync(cancellationToken);

        return new MonthlyExpenses(expenses.Sum(expense => expense.Value), expenses.Select(Describe).ToList());
    }

    public async Task<BudgetResult<Expense>> CreateAsync(ExpenseData data, CancellationToken cancellationToken)
    {
        if (!await IsActiveCategoryAsync(data.CategoryId, cancellationToken))
        {
            return new(BudgetStatus.InactiveCategory);
        }

        var description = data.Description.Trim();
        IReadOnlyList<VariableExpense> expenses = data.Installments is { } installments
            ? VariableExpense.Split(description, data.Value, data.Date, data.CategoryId, installments)
            :
            [
                new VariableExpense
                {
                    Description = description,
                    Value = data.Value,
                    Date = data.Date,
                    CategoryId = data.CategoryId
                }
            ];
        context.VariableExpenses.AddRange(expenses);
        await context.SaveChangesAsync(cancellationToken);
        return new(BudgetStatus.Success, Describe(expenses[0]));
    }

    public async Task<BudgetResult<Expense>> UpdateAsync(Guid id, ExpenseData data, CancellationToken cancellationToken)
    {
        var expense = await FindAsync(id, cancellationToken);

        if (expense is null)
        {
            return new(BudgetStatus.NotFound);
        }

        if (expense.CategoryId != data.CategoryId
            && !await IsActiveCategoryAsync(data.CategoryId, cancellationToken))
        {
            return new(BudgetStatus.InactiveCategory);
        }

        expense.Description = data.Description.Trim();
        expense.Value = data.Value;
        expense.Date = data.Date;
        expense.CategoryId = data.CategoryId;
        await context.SaveChangesAsync(cancellationToken);
        return new(BudgetStatus.Success, Describe(expense));
    }

    public async Task<bool> DeleteAsync(Guid id, bool allInstallments, CancellationToken cancellationToken)
    {
        var expense = await FindAsync(id, cancellationToken);

        if (expense is null)
        {
            return false;
        }

        if (allInstallments && expense.InstallmentGroupId is { } groupId)
        {
            context.VariableExpenses.RemoveRange(await context.VariableExpenses
                .Where(item => item.InstallmentGroupId == groupId)
                .ToListAsync(cancellationToken));
        }
        else
        {
            context.VariableExpenses.Remove(expense);
        }

        await context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static Expense Describe(VariableExpense expense) =>
        new(
            expense.Id,
            expense.Description,
            expense.Value,
            expense.Date,
            expense.CategoryId,
            expense.Source,
            expense.InstallmentNumber,
            expense.InstallmentCount);

    private Task<VariableExpense?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.VariableExpenses.SingleOrDefaultAsync(expense => expense.Id == id, cancellationToken);

    private Task<bool> IsActiveCategoryAsync(Guid categoryId, CancellationToken cancellationToken) =>
        context.ExpenseCategories.AnyAsync(
            category => category.Id == categoryId && category.IsActive,
            cancellationToken);
}
