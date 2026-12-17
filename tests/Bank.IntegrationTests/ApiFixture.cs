using Bank.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Bank.IntegrationTests;

/// <summary>
/// Starts the real API in memory against a fresh SQL Server database (migrations applied),
/// and drops the database afterwards. Limits are lowered so limit tests stay small.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const decimal PerTransferLimit = 5_000m;
    public const decimal DailyLimit = 8_000m;

    private const string LocalServer =
        "Server=localhost,14333;User Id=sa;Password=Local_Dev_Passw0rd!;TrustServerCertificate=True;Encrypt=True";

    private readonly string _connectionString = new SqlConnectionStringBuilder(
        Environment.GetEnvironmentVariable("TEST_SQL_CONNECTION") ?? LocalServer)
    {
        InitialCatalog = $"BankTests_{Guid.NewGuid():N}",
    }.ConnectionString;

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("ConnectionStrings:Bank", _connectionString);
            b.UseSetting("Auth:Audience", TestTokens.Audience);
            b.UseSetting("Auth:Scope", TestTokens.Scope);
            b.UseSetting("Bank:PerTransferLimit", PerTransferLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));
            b.UseSetting("Bank:DailyLimit", DailyLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));
            b.UseSetting("RateLimits:PerMinute", "1000");

            b.ConfigureTestServices(services =>
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, o =>
                {
                    o.Authority = null;
                    o.Configuration = new OpenIdConnectConfiguration(); // no metadata download
                    o.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidIssuer = TestTokens.Issuer,
                        ValidAudience = TestTokens.Audience,
                        IssuerSigningKey = TestTokens.Key,
                        NameClaimType = "name",
                    };
                }));
        });

        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BankDbContext>().Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<BankDbContext>().Database.EnsureDeletedAsync();
        }

        await Factory.DisposeAsync();
    }

    public BankClient NewUser(string name = "Test User") => BankClient.Create(this, Guid.NewGuid().ToString(), name);

    /// <summary>Books must always balance: each balance equals its ledger sum, and all balances sum to zero.</summary>
    public async Task AssertBooksBalanceAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BankDbContext>();

        var accounts = await db.Accounts.AsNoTracking().Select(a => new { a.Id, a.Balance }).ToListAsync();
        var ledger = await db.LedgerEntries.AsNoTracking()
            .GroupBy(e => e.AccountId)
            .Select(g => new { AccountId = g.Key, Sum = g.Sum(e => e.Amount) })
            .ToDictionaryAsync(x => x.AccountId, x => x.Sum);

        foreach (var account in accounts)
        {
            Assert.Equal(ledger.GetValueOrDefault(account.Id), account.Balance);
        }

        Assert.Equal(0m, accounts.Sum(a => a.Balance));
        Assert.DoesNotContain(accounts, a => a.Balance < 0 && a.Id != SystemData.EquityIlsAccountId);
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}
