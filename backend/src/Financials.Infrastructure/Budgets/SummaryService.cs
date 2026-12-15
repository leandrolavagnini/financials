using Financials.Application.Budgets;
using Financials.Domain.Budgets;
using Financials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Financials.Infrastructure.Budgets;

public sealed class SummaryService(ApplicationDbContext context) : ISummaryService
{
    public async Task<MonthlySummary> GetAsync(DateOnly month, CancellationToken cancellationToken)
    {
        var start = Month.Of(month);
        var end = start.AddMonths(1);

        var items = await context.RecurringItems
            .AsNoTracking()
            .Include(item => item.Amounts)
            .ToListAsync(cancellationToken);
        var expenses = await context.VariableExpenses
            .AsNoTracking()
            .Where(expense => expense.Date >= start && expense.Date < end)
            .ToListAsync(cancellationToken);
        var categories = await context.ExpenseCategories.AsNoTracking().ToListAsync(cancellationToken);
        var rates = await context.InvestmentRates.AsNoTracking().ToListAsync(cancellationToken);

        return MonthlySummary.Calculate(start, items, expenses, categories, rates);
    }
}
