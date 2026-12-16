using Financials.Application.Abstractions;
using Financials.Domain.Ai;
using Financials.Domain.Budgets;
using Financials.Domain.Households;
using Financials.Infrastructure.Households;
using Financials.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Financials.Infrastructure.Persistence;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, ICurrentGroup currentGroup)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options), IGroupScopedContext
{
    public Guid? CurrentGroupId => currentGroup.Id;

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<HouseholdGroup> HouseholdGroups => Set<HouseholdGroup>();

    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();

    public DbSet<RecurringItem> RecurringItems => Set<RecurringItem>();

    public DbSet<InvestmentRate> InvestmentRates => Set<InvestmentRate>();

    public DbSet<VariableExpense> VariableExpenses => Set<VariableExpense>();

    public DbSet<AiSettings> AiSettings => Set<AiSettings>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
        builder.ApplyGroupOwnership(this);
    }
}
