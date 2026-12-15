namespace Financials.Application.Households;

public sealed record HouseholdMember(string Email, bool IsCurrentUser);

public enum AddMemberStatus
{
    Added,
    UnknownEmail,
    AlreadyMember
}

public sealed record AddMemberResult(AddMemberStatus Status, HouseholdMember? Member = null);
