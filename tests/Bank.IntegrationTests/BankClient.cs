using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Bank.IntegrationTests;

/// <summary>An HTTP client signed in as one test user, with small helpers for the bank API.</summary>
public sealed class BankClient
{
    private BankClient(HttpClient http) => Http = http;

    public HttpClient Http { get; }

    public static BankClient Create(ApiFixture fixture, string oid, string name)
    {
        var http = fixture.Factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(oid, name));
        return new BankClient(http);
    }

    public async Task<JsonElement> GetJsonAsync(string url)
    {
        var response = await Http.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public async Task<IReadOnlyList<Account>> AccountsAsync() =>
        (await GetJsonAsync("/api/v1/accounts")).EnumerateArray()
            .Select(a => new Account(
                a.GetProperty("id").GetGuid(),
                a.GetProperty("accountNumber").GetString()!,
                a.GetProperty("type").GetString()!,
                Money(a.GetProperty("balance"))))
            .ToList();

    public async Task<Account> AccountAsync(string type) => (await AccountsAsync()).Single(a => a.Type == type);

    public Task<HttpResponseMessage> TransferAsync(
        Guid sourceAccountId, string destinationNumber, decimal amount, Guid? key = null, string? reference = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/transfers")
        {
            Content = JsonContent.Create(new
            {
                sourceAccountId,
                destinationAccountNumber = destinationNumber,
                amount = amount.ToString("0.00###", CultureInfo.InvariantCulture),
                currency = "ILS",
                reference,
            }),
        };
        request.Headers.Add("Idempotency-Key", (key ?? Guid.NewGuid()).ToString());
        return Http.SendAsync(request);
    }

    public static decimal Money(JsonElement value) =>
        decimal.Parse(value.GetString()!, CultureInfo.InvariantCulture);

    public sealed record Account(Guid Id, string Number, string Type, decimal Balance);
}
