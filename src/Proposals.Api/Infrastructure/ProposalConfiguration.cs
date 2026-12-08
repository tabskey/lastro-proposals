using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using Proposals.Api.Domain;

namespace Proposals.Api.Infrastructure;

public class ProposalConfiguration : IEntityTypeConfiguration<Proposal>
{
    public void Configure(EntityTypeBuilder<Proposal> builder)
    {
        builder.ToTable("Proposals");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.HasIndex(p => p.CustomerId).IsUnique();

        // Get-only properties are not mapped by convention.
        builder.Property(p => p.CustomerId);
        builder.Property(p => p.Score);
        builder.Property(p => p.MaxCards);

        builder.Property(p => p.Status)
            .HasConversion(new EnumToStringConverter<ProposalStatus>())
            .HasColumnType("varchar(10)")
            .HasMaxLength(10)
            .IsUnicode(false)
            .IsRequired();
        builder.Property(p => p.LimitPerCard).HasColumnType("decimal(18,2)");
        builder.Property(p => p.CreatedAt).HasColumnType("datetimeoffset");
    }
}
