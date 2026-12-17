using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Bank.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ApiTests(ApiFixture fx)
{
    private static async Task<JsonElement> Body(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task Requests_without_a_token_get_401() // E14
    {
        var response = await fx.Factory.CreateClient().GetAsync("/api/v1/accounts");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_without_the_api_scope_gets_403()
    {
        var client = fx.Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", TestTokens.Create(Guid.NewGuid().ToString(), "X", scope: "other"));

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/accounts")).StatusCode);
    }

    [Fact]
    public async Task Health_is_public() =>
        Assert.Equal(HttpStatusCode.OK, (await fx.Factory.CreateClient().GetAsync("/health")).StatusCode);

    [Fact]
    public async Task New_user_gets_funded_checking_and_savings() // US-02
    {
        var accounts = await fx.NewUser().AccountsAsync();

        Assert.Equal(10_000m, accounts.Single(a => a.Type == "Checking").Balance);
        Assert.Equal(5_000m, accounts.Single(a => a.Type == "Savings").Balance);
    }

    [Fact]
    public async Task Own_transfer_completes_and_appears_in_history() // US-05, US-04
    {
        var user = fx.NewUser();
        var checking = await user.AccountAsync("Checking");
        var savings = await user.AccountAsync("Savings");

        var response = await user.TransferAsync(checking.Id, savings.Number, 300m, reference: "Saving up");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Completed", (await Body(response)).GetProperty("status").GetString());
        Assert.Equal(9_700m, (await user.AccountAsync("Checking")).Balance);

        var latest = (await user.GetJsonAsync($"/api/v1/accounts/{checking.Id}/transactions")).GetProperty("items")[0];
        Assert.Equal("-300.00", latest.GetProperty("amount").GetString());
        Assert.Equal("9700.00", latest.GetProperty("balanceAfter").GetString());
        Assert.Equal("Saving up", latest.GetProperty("reference").GetString());
    }

    [Fact]
    public async Task Third_party_transfer_with_lookup_is_visible_to_the_recipient() // US-06, US-08
    {
        var sender = fx.NewUser("Dan Levi");
        var recipient = fx.NewUser("Noa Cohen");
        var source = await sender.AccountAsync("Checking");
        var target = await recipient.AccountAsync("Checking");

        var lookup = await sender.GetJsonAsync($"/api/v1/recipients/lookup?accountNumber={target.Number}");
        Assert.Equal("Noa C***", lookup.GetProperty("maskedName").GetString());

        var transfer = await Body(await sender.TransferAsync(source.Id, target.Number, 500m, reference: "Rent"));
        var transferId = transfer.GetProperty("id").GetGuid();

        var seen = await recipient.GetJsonAsync($"/api/v1/transfers/{transferId}");
        Assert.Equal("Received", seen.GetProperty("direction").GetString());
        Assert.Equal("Rent", seen.GetProperty("reference").GetString());
        Assert.Equal(10_500m, (await recipient.AccountAsync("Checking")).Balance);

        // A third customer cannot see it (E17).
        Assert.Equal(HttpStatusCode.NotFound, (await fx.NewUser().Http.GetAsync($"/api/v1/transfers/{transferId}")).StatusCode);
    }

    [Fact]
    public async Task Another_customers_account_is_404_everywhere() // FR-51, RULE-03
    {
        var victim = await fx.NewUser().AccountAsync("Checking");
        var attacker = fx.NewUser();
        var mine = await attacker.AccountAsync("Savings");

        Assert.Equal(HttpStatusCode.NotFound, (await attacker.Http.GetAsync($"/api/v1/accounts/{victim.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await attacker.Http.GetAsync($"/api/v1/accounts/{victim.Id}/transactions")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await attacker.TransferAsync(victim.Id, mine.Number, 100m)).StatusCode);
    }

    [Fact]
    public async Task Same_idempotency_key_replays_and_different_body_is_422() // E1, E2
    {
        var user = fx.NewUser();
        var checking = await user.AccountAsync("Checking");
        var savings = await user.AccountAsync("Savings");
        var key = Guid.NewGuid();

        var first = await Body(await user.TransferAsync(checking.Id, savings.Number, 100m, key));
        var replay = await user.TransferAsync(checking.Id, savings.Number, 100m, key);
        var reused = await user.TransferAsync(checking.Id, savings.Number, 999m, key);

        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal(first.GetProperty("id").GetGuid(), (await Body(replay)).GetProperty("id").GetGuid());
        Assert.Equal((HttpStatusCode)422, reused.StatusCode);
        Assert.Equal(9_900m, (await user.AccountAsync("Checking")).Balance);
    }

    [Fact]
    public async Task Insufficient_funds_returns_201_rejected_with_reason() // AD4
    {
        var user = fx.NewUser();
        var savings = await user.AccountAsync("Savings");
        var checking = await user.AccountAsync("Checking");

        var body = await Body(await user.TransferAsync(savings.Id, checking.Number, 5_000.01m));

        Assert.Equal("Rejected", body.GetProperty("status").GetString());
        Assert.Equal("INSUFFICIENT_FUNDS", body.GetProperty("rejectionCode").GetString());
    }

    [Fact]
    public async Task Malformed_amount_returns_400_and_stores_nothing() // E8
    {
        var user = fx.NewUser();
        var checking = await user.AccountAsync("Checking");
        var savings = await user.AccountAsync("Savings");

        var response = await user.TransferAsync(checking.Id, savings.Number, 10.005m);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var transfers = await user.GetJsonAsync("/api/v1/transfers");
        Assert.DoesNotContain(transfers.GetProperty("items").EnumerateArray(), t => t.GetProperty("direction").GetString() == "Sent");
    }
}
