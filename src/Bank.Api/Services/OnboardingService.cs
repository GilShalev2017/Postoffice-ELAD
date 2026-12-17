using Bank.Api.Data;
using Bank.Api.Data.Configurations;
using Bank.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Bank.Api.Services;

/// <summary>
/// D3 sandbox onboarding: the first call from an unknown Entra identity creates a customer with a
/// Checking and a Savings account, each funded by an opening deposit from bank equity.
/// Safe under parallel first calls (E12).
/// </summary>
public sealed class OnboardingService(BankDbContext db, AuditLog audit, TimeProvider time, BankOptions options)
{
    public async Task<Customer> EnsureCustomerAsync(string externalId, string displayName, CancellationToken ct)
    {
        var existing = await FindAsync(externalId, ct);
        if (existing is not null)
        {
            return existing;
        }

        try
        {
            return await db.InTransactionAsync(() => CreateAsync(externalId, displayName, ct), ct);
        }
        catch (DbUpdateException ex) when (BankDbContext.IsUniqueViolation(ex, CustomerConfiguration.ExternalIdIndex))
        {
            // A parallel first request created the customer; use theirs.
            return await FindAsync(externalId, ct)
                ?? throw new InvalidOperationException("Customer missing after a duplicate insert.", ex);
        }
    }

    private Task<Customer?> FindAsync(string externalId, CancellationToken ct) =>
        db.Customers.AsNoTracking().SingleOrDefaultAsync(c => c.ExternalId == externalId, ct);

    private async Task<Customer> CreateAsync(string externalId, string displayName, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var currency = options.DefaultCurrency;

        var customer = Customer.Register(externalId, displayName, now);
        db.Customers.Add(customer);

        // Locking equity serialises concurrent onboardings so its balance stays correct.
        var equity = await db.LockEquityAccountAsync(currency, ct);

        (AccountType Type, decimal Deposit)[] plan =
        [
            (AccountType.Checking, options.OpeningDepositChecking),
            (AccountType.Savings, options.OpeningDepositSavings),
        ];

        foreach (var (type, deposit) in plan)
        {
            var account = Account.Open(customer.Id, type, currency, AccountNumber.Generate(), now);
            db.Accounts.Add(account);
            if (deposit <= 0m)
            {
                continue;
            }

            var transfer = Transfer.Create(
                equity.CustomerId, Guid.NewGuid(), [], equity.Id, account.Id, deposit, currency,
                reference: null, TransferKind.OpeningDeposit, now);
            var (debit, credit) = TransferExecutor.Execute(transfer, equity, account, now);
            db.Transfers.Add(transfer);
            db.LedgerEntries.AddRange(debit, credit);
        }

        await audit.WriteAsync(AuditEventTypes.CustomerOnboarded, "Success", new { CustomerId = customer.Id }, ct);
        await db.SaveChangesAsync(ct);
        return customer;
    }
}
