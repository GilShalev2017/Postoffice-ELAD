using Bank.Domain.Customers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bank.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public const string ExternalIdIndex = "UX_Customers_ExternalId";

    public void Configure(EntityTypeBuilder<Customer> b)
    {
        b.ToTable("Customers");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.ExternalId).HasMaxLength(64).IsRequired();
        b.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
        b.HasIndex(x => x.ExternalId).IsUnique().HasDatabaseName(ExternalIdIndex); // E12

        b.HasData(new
        {
            Id = SystemData.SystemCustomerId,
            ExternalId = SystemData.SystemExternalId,
            DisplayName = "Bank",
            IsSystem = true,
            CreatedAt = SystemData.SeededAt,
        });
    }
}
