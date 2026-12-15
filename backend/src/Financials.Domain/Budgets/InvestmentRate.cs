using Financials.Domain.Common;

namespace Financials.Domain.Budgets;

public sealed class InvestmentRate : BasicEntity, IGroupOwned
{
    public Guid GroupId { get; set; }

    public required DateOnly Month { get; init; }

    public required decimal Percentage { get; set; }
}
