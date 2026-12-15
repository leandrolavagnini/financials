namespace Financials.Infrastructure.Households;

public interface IGroupScopedContext
{
    Guid? CurrentGroupId { get; }
}
