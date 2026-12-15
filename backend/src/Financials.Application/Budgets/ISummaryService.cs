using Financials.Domain.Budgets;

namespace Financials.Application.Budgets;

public interface ISummaryService
{
    Task<MonthlySummary> GetAsync(DateOnly month, CancellationToken cancellationToken);
}
