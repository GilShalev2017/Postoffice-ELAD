using Bank.Application;
using Bank.Application.Abstractions;
using Bank.Application.Onboarding;
using Bank.Domain.Accounts;
using Bank.Domain.Customers;
using Bank.UnitTests.Application.Fakes;

namespace Bank.UnitTests.Application;

public class OnboardingServiceTests
{
    private readonly FakeBankStore _store = new();
    private readonly FakeAuditLog _audit = new();
    private readonly OnboardingService _service;

    public OnboardingServiceTests() =>
        _service = new OnboardingService(_store, _audit, new FakeClock(), new BankOptions());

    [Fact]
    public async Task First_call_creates_customer_with_funded_checking_and_savings() // US-02 #1
    {
        var customer = await _service.EnsureCustomerAsync("oid-1", "Dan Levi", default);

        var accounts = _store.Accounts.Where(a => a.CustomerId == customer.Id).ToList();
        Assert.Equal(10_000m, accounts.Single(a => a.Type == AccountType.Checking).Balance);
        Assert.Equal(5_000m, accounts.Single(a => a.Type == AccountType.Savings).Balance);
        Assert.All(accounts, a => Assert.Equal("ILS", a.Currency));

        // The books balance: equity paid out exactly what customers received.
        var equity = _store.Accounts.Single(a => a.IsSystem);
        Assert.Equal(-15_000m, equity.Balance);
        Assert.Equal(0m, _store.Ledger.Sum(e => e.Amount));
        Assert.Contains(_audit.Events, e => e.EventType == AuditEventTypes.CustomerOnboarded);
    }

    [Fact]
    public async Task Second_call_returns_the_same_customer_without_new_accounts() // US-02 #3
    {
        var first = await _service.EnsureCustomerAsync("oid-1", "Dan Levi", default);
        var second = await _service.EnsureCustomerAsync("oid-1", "Dan Levi", default);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(2, _store.Accounts.Count(a => a.CustomerId == first.Id));
    }

    [Fact]
    public async Task Losing_the_parallel_first_call_race_returns_the_existing_customer() // E12
    {
        var winner = Customer.Register("oid-1", "Dan Levi", TestData.Now);
        _store.OnBeforeSave = () =>
        {
            _store.Customers.Add(winner);
            _store.OnBeforeSave = null;
        };

        var result = await _service.EnsureCustomerAsync("oid-1", "Dan Levi", default);

        Assert.Equal(winner.Id, result.Id);
        Assert.Single(_store.Customers, c => c.ExternalId == "oid-1");
    }
}
