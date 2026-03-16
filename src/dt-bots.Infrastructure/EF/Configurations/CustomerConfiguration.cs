using dt_bots.Domain.Aggregates.Customer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace dt_bots.Infrastructure.EF.Configurations;

public class CustomerConfiguration: IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable(nameof(Customer));
        
        builder.HasKey(a => a.Id);
        
        builder.Property(a => a.CustomerId)
            .IsRequired();
        
        builder.Property(a => a.RequestedDeepLink)
            .HasMaxLength(100)
            .IsRequired(false);

        builder.OwnsOne(a => a.ChatId, un =>
        {
            un.Property(u => u.Value)
                .HasColumnName(nameof(Customer.ChatId))
                .IsRequired(false)
                .HasMaxLength(100);
        });
        builder.Property<string>("ChatIdValue")
            .HasColumnName("ChatId")
            .HasMaxLength(100);
        
        builder.Property(a => a.Platform)
            .IsRequired();
    }
}