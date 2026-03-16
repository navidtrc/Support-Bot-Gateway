using dt_bots.Domain.Aggregates.Company;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dt_bots.Infrastructure.EF.Configurations;

public class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.ToTable(nameof(Company));

        builder.HasKey(a => a.Id);

        builder.Property(a => a.CompanyId)
            .IsRequired(true);

        builder.Property(a => a.ApiKey)
            .IsRequired(true)
            .HasMaxLength(100);

        builder.HasIndex(a => new { a.CompanyId, a.ApiKey })
            .IsUnique(true);

        builder.OwnsOne(a => a.TelegramToken, un =>
        {
            un.Property(u => u.Value)
                .HasColumnName(nameof(Company.TelegramToken))
                .IsRequired(false)
                .HasMaxLength(100);
        });
       
        builder.OwnsOne(a => a.BaleToken, un =>
        {
            un.Property(u => u.Value)
                .HasColumnName(nameof(Company.BaleToken))
                .IsRequired(false)
                .HasMaxLength(100);
        });
      
    }
}