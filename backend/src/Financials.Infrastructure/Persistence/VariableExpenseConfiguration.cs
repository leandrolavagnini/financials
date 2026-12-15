using Financials.Domain.Budgets;
using Financials.Domain.Households;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financials.Infrastructure.Persistence;

public sealed class VariableExpenseConfiguration : IEntityTypeConfiguration<VariableExpense>
{
    public void Configure(EntityTypeBuilder<VariableExpense> builder)
    {
        builder.Property(expense => expense.Id).ValueGeneratedNever();
        builder.Property(expense => expense.Description).HasMaxLength(VariableExpense.DescriptionMaxLength);
        builder.Property(expense => expense.Value).HasPrecision(14, 2);
        builder.HasIndex(expense => new { expense.GroupId, expense.Date });
        builder.HasOne<HouseholdGroup>()
            .WithMany()
            .HasForeignKey(expense => expense.GroupId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ExpenseCategory>()
            .WithMany()
            .HasForeignKey(expense => expense.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
