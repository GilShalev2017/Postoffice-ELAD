using Bank.Domain.Accounts;
using Bank.Domain.Ledger;
using Bank.Domain.Transfers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bank.Infrastructure.Persistence.Configurations;

internal sealed class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public void Configure(EntityTypeBuilder<LedgerEntry> b)
    {
        b.ToTable("LedgerEntries", t => t.HasCheckConstraint("CK_LedgerEntries_Amount", "[Amount] <> 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.BalanceAfter).HasPrecision(19, 4);
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();

        // History paging: WHERE AccountId = @a AND Id < @cursor ORDER BY Id DESC.
        b.HasIndex(x => new { x.AccountId, x.Id }).IsDescending(false, true);

        b.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Transfer>().WithMany().HasForeignKey(x => x.TransferId).OnDelete(DeleteBehavior.Restrict);
    }
}
