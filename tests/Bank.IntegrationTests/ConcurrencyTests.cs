using System.Net.Http.Json;
using System.Text.Json;

namespace Bank.IntegrationTests;

/// <summary>
/// Real parallel requests against SQL Server. These prove the AD3 locking: without it,
/// these tests fail by overdrawing accounts or exceeding the daily limit.
/// </summary>
[Collection(ApiCollection.Name)]
public class ConcurrencyTests(ApiFixture fx)
{
    private static async Task<string[]> StatusesAsync(IEnumerable<Task<HttpResponseMessage>> requests)
    {
        var responses = await Task.WhenAll(requests);
        Assert.All(responses, r => Assert.Equal(System.Net.HttpStatusCode.Created, r.StatusCode));
        var bodies = await Task.WhenAll(responses.Select(r => r.Content.ReadFromJsonAsync<JsonElement>()));
        return bodies.Select(b => b.GetProperty("status").GetString()!).ToArray();
    }

    [Fact]
    public async Task Parallel_transfers_never_overdraw_an_account() // E3, US-07 #1
    {
        var user = fx.NewUser();
        var checking = await user.AccountAsync("Checking"); // 10,000
        var savings = await user.AccountAsync("Savings");

        var statuses = await StatusesAsync(Enumerable.Range(0, 8)
            .Select(_ => user.TransferAsync(checking.Id, savings.Number, 3_000m)));

        Assert.Equal(3, statuses.Count(s => s == "Completed"));
        Assert.Equal(5, statuses.Count(s => s == "Rejected"));
        Assert.Equal(1_000m, (await user.AccountAsync("Checking")).Balance);
        await fx.AssertBooksBalanceAsync();
    }

    [Fact]
    public async Task Daily_limit_holds_across_two_source_accounts_in_parallel() // E4
    {
        var sender = fx.NewUser();
        var checking = await sender.AccountAsync("Checking");
        var savings = await sender.AccountAsync("Savings");
        var target = await fx.NewUser().AccountAsync("Checking");

        // Daily limit is 8,000 in tests: at most two 3,000 transfers may complete.
        var statuses = await StatusesAsync(Enumerable.Range(0, 6)
            .Select(i => sender.TransferAsync(i % 2 == 0 ? checking.Id : savings.Id, target.Number, 3_000m)));

        Assert.Equal(2, statuses.Count(s => s == "Completed"));
        var limits = await sender.GetJsonAsync("/api/v1/transfers/limits");
        Assert.Equal(6_000m, BankClient.Money(limits.GetProperty("usedToday")));
        await fx.AssertBooksBalanceAsync();
    }

    [Fact]
    public async Task Opposite_transfers_in_parallel_do_not_deadlock() // E5, US-07 #2
    {
        var a = fx.NewUser();
        var b = fx.NewUser();
        var aChecking = await a.AccountAsync("Checking");
        var bChecking = await b.AccountAsync("Checking");

        var requests = Enumerable.Range(0, 5).SelectMany(_ => new[]
        {
            a.TransferAsync(aChecking.Id, bChecking.Number, 100m),
            b.TransferAsync(bChecking.Id, aChecking.Number, 100m),
        });
        var statuses = await StatusesAsync(requests);

        Assert.All(statuses, s => Assert.Equal("Completed", s));
        Assert.Equal(10_000m, (await a.AccountAsync("Checking")).Balance);
        Assert.Equal(10_000m, (await b.AccountAsync("Checking")).Balance);
        await fx.AssertBooksBalanceAsync();
    }

    [Fact]
    public async Task Parallel_first_calls_create_one_customer() // E12, US-02 #2
    {
        var user = BankClient.Create(fx, Guid.NewGuid().ToString(), "Parallel Person");

        var ids = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(async _ => (await user.GetJsonAsync("/api/v1/me")).GetProperty("id").GetGuid()));

        Assert.Single(ids.Distinct());
        Assert.Equal(2, (await user.AccountsAsync()).Count);
        await fx.AssertBooksBalanceAsync();
    }
}
