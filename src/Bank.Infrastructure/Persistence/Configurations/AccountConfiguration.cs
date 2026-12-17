using Bank.Domain.Accounts;
using Bank.Domain.Customers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bank.Infrastructure.Persistence.Configurations;

internal sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> b)
    {
        b.ToTable("Accounts", t =>
            // Last line of defence for D5: a customer balance can never go below its overdraft limit.
            t.HasCheckConstraint("CK_Accounts_Balance", "[Type] = 'System' OR [Balance] >= -[OverdraftLimit]"));

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.AccountNumber).HasMaxLength(10).IsFixedLength().IsUnicode(false).IsRequired();
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Currency).HasMaxLength(3).IsFixedLength().IsUnicode(false).IsRequired();
        b.Property(x => x.Balance).HasPrecision(19, 4);
        b.Property(x => x.OverdraftLimit).HasPrecision(19, 4);
        b.Property(x => x.RowVersion).IsRowVersion(); // safety net (AD3)

        b.HasIndex(x => x.AccountNumber).IsUnique();
        b.HasIndex(x => x.CustomerId);
        b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);

        b.HasData(new
        {
            Id = SystemData.EquityIlsAccountId,
            CustomerId = SystemData.SystemCustomerId,
            AccountNumber = SystemData.EquityIlsAccountNumber,
            Type = AccountType.System,
            Currency = "ILS",
            Status = AccountStatus.Active,
            Balance = 0m,
            OverdraftLimit = 0m,
            CreatedAt = SystemData.SeededAt,
        });
    }
}
