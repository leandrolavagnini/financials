using Financials.Application.Abstractions;
using Financials.Application.Households;
using Financials.Infrastructure.Identity;
using Financials.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Financials.Infrastructure.Households;

public sealed class HouseholdService(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext context,
    ICurrentUser currentUser,
    ICurrentGroup currentGroup) : IHouseholdService
{
    public async Task<IReadOnlyList<HouseholdMember>> GetMembersAsync(CancellationToken cancellationToken)
    {
        var groupId = RequireGroup();
        var userId = currentUser.Id;

        return await context.Users
            .AsNoTracking()
            .Where(user => user.GroupId == groupId)
            .OrderBy(user => user.Email)
            .Select(user => new HouseholdMember(user.Email!, user.Id == userId))
            .ToListAsync(cancellationToken);
    }

    public async Task<AddMemberResult> AddMemberAsync(string email, CancellationToken cancellationToken)
    {
        var groupId = RequireGroup();
        var user = await userManager.FindByEmailAsync(email);

        if (user is null)
        {
            return new AddMemberResult(AddMemberStatus.UnknownEmail);
        }

        if (user.GroupId == groupId)
        {
            return new AddMemberResult(AddMemberStatus.AlreadyMember);
        }

        user.GroupId = groupId;
        await context.SaveChangesAsync(cancellationToken);
        return new AddMemberResult(AddMemberStatus.Added, new HouseholdMember(user.Email!, false));
    }

    private Guid RequireGroup() =>
        currentGroup.Id ?? throw new InvalidOperationException("The current user has no group.");
}
