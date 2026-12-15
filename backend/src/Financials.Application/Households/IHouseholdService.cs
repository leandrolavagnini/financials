namespace Financials.Application.Households;

public interface IHouseholdService
{
    Task<IReadOnlyList<HouseholdMember>> GetMembersAsync(CancellationToken cancellationToken);

    Task<AddMemberResult> AddMemberAsync(string email, CancellationToken cancellationToken);
}
