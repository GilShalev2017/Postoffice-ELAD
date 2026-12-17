using Bank.Domain.Accounts;
using Bank.Domain.Customers;
using Bank.Domain.Transfers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bank.Infrastructure.Persistence.Configurations;

internal sealed class TransferConfiguration : IEntityTypeConfiguration<Transfer>
{
    public const string IdempotencyIndex = "UX_Transfers_Customer_IdempotencyKey";

    /// <summary>Shadow identity column: an increasing number used as the list cursor.</summary>
    public const string Sequence = "Seq";

    public void Configure(EntityTypeBuilder<Transfer> b)
    {
        b.ToTable("Transfers", t => t.HasCheckConstraint("CK_Transfers_Amount", "[Amount] > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property<long>(Sequence).UseIdentityColumn();
        b.HasIndex(Sequence).IsUnique();

        b.Property(x => x.RequestHash).HasMaxLength(32);
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.Currency).HasMaxLength(3).IsFixedLength().IsUnicode(false);
        b.Property(x => x.Reference).HasMaxLength(140);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.RejectionCode).HasConversion<string>().HasMaxLength(40);

        // E1/E2 and the same-key race: one transfer per customer and key.
        b.HasIndex(x => new { x.CustomerId, x.IdempotencyKey }).IsUnique().HasDatabaseName(IdempotencyIndex);
        // Daily-limit sums (D8).
        b.HasIndex(x => new { x.CustomerId, x.Kind, x.Status, x.CreatedAt });
        // "Received" list.
        b.HasIndex(x => x.DestinationAccountId);

        b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.SourceAccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.DestinationAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}
