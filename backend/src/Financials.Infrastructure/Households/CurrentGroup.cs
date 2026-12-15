using Financials.Application.Abstractions;

namespace Financials.Infrastructure.Households;

public sealed class CurrentGroup : ICurrentGroup
{
    public Guid? Id { get; set; }
}
