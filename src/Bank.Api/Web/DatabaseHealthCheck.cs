using Bank.Api.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Bank.Api.Web;

public sealed class DatabaseHealthCheck(BankDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Database unreachable.");
        }
        catch (Exception ex)
        {
            // Also covers a malformed connection string (e.g. an unresolved Key Vault reference).
            return HealthCheckResult.Unhealthy("Database check failed.", ex);
        }
    }
}
