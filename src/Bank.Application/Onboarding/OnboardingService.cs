using Bank.Application.Abstractions;
using Bank.Domain.Accounts;
using Bank.Domain.Customers;
using Bank.Domain.Transfers;

namespace Bank.Application.Onboarding;

/// <summary>
/// D3 sandbox onboarding: the first call from an unknown Entra identity creates a customer
/// with a Checking and a Savings account, each funded by an opening deposit from bank equity.
/// Safe under parallel first calls (E12).
/// </summary>
public sealed class OnboardingService(IBankStore store, IAuditLog audit, IClock clock, BankOptions options)
{
    public async Task<Customer> EnsureCustomerAsync(string externalId, string displayName, CancellationToken ct)
    {
        var existing = await store.FindCustomerByExternalIdAsync(externalId, ct);
        if (existing is not null)
        {
            return existing;
        }

        try
        {
            return await store.InTransactionAsync(c => CreateAsync(externalId, displayName, c), ct);
        }
        catch (DuplicateCustomerException)
        {
            // Another request created the customer first; use theirs.
            return await store.FindCustomerByExternalIdAsync(externalId, ct)
                ?? throw new InvalidOperationException("Customer vanished after a duplicate insert.");
        }
    }

    private async Task<Customer> CreateAsync(string externalId, string displayName, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var currency = options.DefaultCurrency;

        var customer = Customer.Register(externalId, displayName, now);
        store.Add(customer);

        // Locking equity serialises concurrent onboardings so its cached balance stays correct.
        var equity = await store.LockEquityAccountAsync(currency, ct);

        (AccountType Type, decimal Deposit)[] plan =
        [
            (AccountType.Checking, options.OpeningDepositChecking),
            (AccountType.Savings, options.OpeningDepositSavings),
        ];

        foreach (var (type, deposit) in plan)
        {
            var account = Account.Open(customer.Id, type, currency, AccountNumber.Generate(), now);
            store.Add(account);

            if (deposit <= 0m)
            {
                continue;
            }

            var transfer = Transfer.Create(
                equity.CustomerId, Guid.NewGuid(), [], equity.Id, account.Id, deposit, currency,
                reference: null, TransferKind.OpeningDeposit, now);
            var (debit, credit) = TransferExecutor.Execute(transfer, equity, account, now);
            store.Add(transfer);
            store.Add(debit);
            store.Add(credit);
        }

        await audit.WriteAsync(new AuditEvent(AuditEventTypes.CustomerOnboarded, "Success", new { CustomerId = customer.Id }), ct);
        await store.SaveChangesAsync(ct);
        return customer;
    }
}
