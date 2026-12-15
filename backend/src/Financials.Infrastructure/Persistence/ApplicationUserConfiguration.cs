using Financials.Domain.Households;
using Financials.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financials.Infrastructure.Persistence;

public sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder) =>
        builder.HasOne<HouseholdGroup>()
            .WithMany()
            .HasForeignKey(user => user.GroupId)
            .OnDelete(DeleteBehavior.Restrict);
}
