using Bank.Application;
using Bank.Application.Transfers;
using Bank.UnitTests.Application.Fakes;

namespace Bank.UnitTests.Application;

public class LookupAndLimitsTests
{
    private readonly FakeBankStore _store = new();
    private readonly FakeAuditLog _audit = new();

    [Fact]
    public async Task Lookup_returns_masked_name_and_currency()
    {
        var account = _store.AddAccount(_store.AddCustomer("Dan Levi").Id);
        var service = new RecipientLookupService(new FakeQueries(_store), _audit);

        var found = Assert.IsType<RecipientLookupResult.Found>(await service.LookupAsync(account.AccountNumber, default));

        Assert.Equal("Dan L***", found.Recipient.MaskedName);
        Assert.Equal("ILS", found.Recipient.Currency);
        Assert.Single(_audit.Events);
    }

    [Fact]
    public async Task Lookup_of_closed_account_looks_the_same_as_missing() // E11
    {
        var account = _store.AddAccount(_store.AddCustomer().Id);
        account.ChangeStatus(Bank.Domain.Accounts.AccountStatus.Closed);
        var service = new RecipientLookupService(new FakeQueries(_store), _audit);

        Assert.IsType<RecipientLookupResult.NotFound>(await service.LookupAsync(account.AccountNumber, default));
    }

    [Fact]
    public async Task Lookup_with_bad_check_digit_is_invalid_and_not_audited() // E9
    {
        var service = new RecipientLookupService(new FakeQueries(_store), _audit);

        Assert.IsType<RecipientLookupResult.Invalid>(await service.LookupAsync("1234567890", default));
        Assert.Empty(_audit.Events);
    }

    [Fact]
    public async Task Limits_show_what_is_left_today()
    {
        var sender = _store.AddCustomer();
        var source = _store.AddAccount(sender.Id, balance: 50_000m);
        var other = _store.AddAccount(_store.AddCustomer("Noa Cohen").Id);
        var clock = new FakeClock();
        var transfers = new TransferService(_store, _audit, clock, new BankOptions());
        await transfers.CreateAsync(sender.Id, new(Guid.NewGuid(), source.Id, other.AccountNumber, 10_000m, "ILS", null), default);

        var limits = await new TransferLimitsService(_store, clock, new BankOptions()).GetAsync(sender.Id, default);

        Assert.Equal(10_000m, limits.UsedToday);
        Assert.Equal(10_000m, limits.RemainingToday);
    }
}
