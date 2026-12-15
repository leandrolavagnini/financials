using System.Reflection;
using Financials.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Financials.Infrastructure.Households;

public static class GroupOwnershipFilters
{
    private static readonly MethodInfo ApplyFilterMethod = typeof(GroupOwnershipFilters)
        .GetMethod(nameof(ApplyFilter), BindingFlags.NonPublic | BindingFlags.Static)!;

    public static void ApplyGroupOwnership<TContext>(this ModelBuilder builder, TContext context)
        where TContext : DbContext, IGroupScopedContext
    {
        var ownedTypes = builder.Model.GetEntityTypes()
            .Select(entityType => entityType.ClrType)
            .Where(type => typeof(IGroupOwned).IsAssignableFrom(type))
            .ToList();

        foreach (var type in ownedTypes)
        {
            ApplyFilterMethod.MakeGenericMethod(type, typeof(TContext)).Invoke(null, [builder, context]);
        }
    }

    private static void ApplyFilter<TEntity, TContext>(ModelBuilder builder, TContext context)
        where TEntity : class, IGroupOwned
        where TContext : DbContext, IGroupScopedContext
    {
        builder.Entity<TEntity>().HasQueryFilter(entity => entity.GroupId == context.CurrentGroupId);
        builder.Entity<TEntity>().HasIndex(entity => entity.GroupId);
    }
}
