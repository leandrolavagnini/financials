using Financials.Domain.Ai;
using Financials.Domain.Households;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financials.Infrastructure.Persistence;

public sealed class AiSettingsConfiguration : IEntityTypeConfiguration<AiSettings>
{
    public void Configure(EntityTypeBuilder<AiSettings> builder)
    {
        builder.Property(settings => settings.Id).ValueGeneratedNever();
        builder.Property(settings => settings.Provider).HasConversion<string>().HasMaxLength(20);
        builder.Property(settings => settings.Model).HasMaxLength(AiSettings.ModelMaxLength);
        builder.Property(settings => settings.EncryptedKey).HasMaxLength(2048);
        builder.Property(settings => settings.KeySuffix).HasMaxLength(AiSettings.KeySuffixLength);
        builder.HasIndex(settings => settings.GroupId).IsUnique();
        builder.HasOne<HouseholdGroup>()
            .WithMany()
            .HasForeignKey(settings => settings.GroupId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
