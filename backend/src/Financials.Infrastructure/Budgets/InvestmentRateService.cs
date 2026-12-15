using Financials.Application.Budgets;
using Financials.Domain.Budgets;
using Financials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Financials.Infrastructure.Budgets;

public sealed class InvestmentRateService(ApplicationDbContext context) : IInvestmentRateService
{
    public async Task<InvestmentRates> GetAsync(DateOnly month, CancellationToken cancellationToken)
    {
        var rates = await context.InvestmentRates
            .AsNoTracking()
            .OrderBy(rate => rate.Month)
            .ToListAsync(cancellationToken);

        return new InvestmentRates(
            Month.EffectiveAt(rates, month, rate => rate.Month)?.Percentage,
            rates.Select(rate => new RateVersion(rate.Month, rate.Percentage)).ToList());
    }

    public async Task SetAsync(DateOnly month, decimal percentage, CancellationToken cancellationToken)
    {
        var start = Month.Of(month);
        var rate = await context.InvestmentRates.SingleOrDefaultAsync(item => item.Month == start, cancellationToken);

        if (rate is null)
        {
            context.InvestmentRates.Add(new InvestmentRate { Month = start, Percentage = percentage });
        }
        else
        {
            rate.Percentage = percentage;
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
