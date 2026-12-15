using Financials.Domain.Common;

namespace Financials.Domain.Budgets;

public sealed class VariableExpense : BasicEntity, IGroupOwned
{
    public const int DescriptionMaxLength = 200;

    public Guid GroupId { get; set; }

    public required string Description { get; set; }

    public required decimal Value { get; set; }

    public required DateOnly Date { get; set; }

    public required Guid CategoryId { get; set; }
}
