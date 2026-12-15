using Financials.Domain.Budgets;
using Financials.Domain.Households;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financials.Infrastructure.Persistence;

public sealed class ExpenseCategoryConfiguration : IEntityTypeConfiguration<ExpenseCategory>
{
    public void Configure(EntityTypeBuilder<ExpenseCategory> builder)
    {
        builder.Property(category => category.Id).ValueGeneratedNever();
        builder.Property(category => category.Name).HasMaxLength(ExpenseCategory.NameMaxLength);
        builder.Property(category => category.NormalizedName).HasMaxLength(ExpenseCategory.NameMaxLength);
        builder.HasIndex(category => new { category.GroupId, category.NormalizedName }).IsUnique();
        builder.HasOne<HouseholdGroup>()
            .WithMany()
            .HasForeignKey(category => category.GroupId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RecurringItemConfiguration : IEntityTypeConfiguration<RecurringItem>
{
    public void Configure(EntityTypeBuilder<RecurringItem> builder)
    {
        builder.Property(item => item.Id).ValueGeneratedNever();
        builder.Property(item => item.Name).HasMaxLength(RecurringItem.NameMaxLength);
        builder.Property(item => item.Kind).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<HouseholdGroup>()
            .WithMany()
            .HasForeignKey(item => item.GroupId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ExpenseCategory>()
            .WithMany()
            .HasForeignKey(item => item.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(item => item.Amounts)
            .WithOne()
            .HasForeignKey(amount => amount.ItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class RecurringAmountConfiguration : IEntityTypeConfiguration<RecurringAmount>
{
    public void Configure(EntityTypeBuilder<RecurringAmount> builder)
    {
        builder.Property(amount => amount.Id).ValueGeneratedNever();
        builder.ToTable("RecurringAmounts");
        builder.Property(amount => amount.Value).HasPrecision(14, 2);
        builder.HasIndex(amount => new { amount.ItemId, amount.Month }).IsUnique();
    }
}

public sealed class InvestmentRateConfiguration : IEntityTypeConfiguration<InvestmentRate>
{
    public void Configure(EntityTypeBuilder<InvestmentRate> builder)
    {
        builder.Property(rate => rate.Id).ValueGeneratedNever();
        builder.Property(rate => rate.Percentage).HasPrecision(5, 2);
        builder.HasIndex(rate => new { rate.GroupId, rate.Month }).IsUnique();
        builder.HasOne<HouseholdGroup>()
            .WithMany()
            .HasForeignKey(rate => rate.GroupId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
