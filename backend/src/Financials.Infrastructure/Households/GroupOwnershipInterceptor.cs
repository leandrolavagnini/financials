using Financials.Application.Abstractions;
using Financials.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Financials.Infrastructure.Households;

public sealed class GroupOwnershipInterceptor(ICurrentGroup currentGroup) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ApplyOwnership(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyOwnership(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyOwnership(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries<IGroupOwned>())
        {
            var groupId = entry.Property(entity => entity.GroupId);

            if (entry.State == EntityState.Added)
            {
                groupId.CurrentValue = currentGroup.Id
                    ?? (groupId.CurrentValue == Guid.Empty
                        ? throw new InvalidOperationException("A group is required to add this record.")
                        : groupId.CurrentValue);
            }
            else if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                if (groupId.OriginalValue != currentGroup.Id || groupId.CurrentValue != groupId.OriginalValue)
                {
                    throw new InvalidOperationException("The record belongs to another group.");
                }
            }
        }
    }
}
