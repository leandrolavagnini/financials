using Financials.Domain.Budgets;

namespace Financials.Application.Budgets;

public sealed record ExpenseData(
    string Description,
    decimal Value,
    DateOnly Date,
    Guid CategoryId,
    int? Installments = null);

public sealed record Expense(
    Guid Id,
    string Description,
    decimal Value,
    DateOnly Date,
    Guid CategoryId,
    ExpenseSource Source,
    int? InstallmentNumber,
    int? InstallmentCount);

public sealed record MonthlyExpenses(decimal Total, IReadOnlyList<Expense> Expenses);

public interface IVariableExpenseService
{
    Task<MonthlyExpenses> ListAsync(DateOnly month, CancellationToken cancellationToken);

    Task<BudgetResult<Expense>> CreateAsync(ExpenseData data, CancellationToken cancellationToken);

    Task<BudgetResult<Expense>> UpdateAsync(Guid id, ExpenseData data, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(Guid id, bool allInstallments, CancellationToken cancellationToken);
}
