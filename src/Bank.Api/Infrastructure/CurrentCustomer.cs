using Bank.Application.Onboarding;
using Bank.Domain.Customers;

namespace Bank.Api.Infrastructure;

/// <summary>
/// Maps the signed-in Entra identity (oid) to our Customer, onboarding it on first use (D3).
/// Cached for the rest of the request.
/// </summary>
public sealed class CurrentCustomer(IHttpContextAccessor accessor, OnboardingService onboarding)
{
    private Customer? _customer;

    public async Task<Customer> GetAsync(CancellationToken ct)
    {
        if (_customer is not null)
        {
            return _customer;
        }

        var user = accessor.HttpContext?.User ?? throw new InvalidOperationException("No HTTP request.");
        var oid = user.FindFirst("oid")?.Value ?? throw new InvalidOperationException("Token has no oid claim.");
        var name = user.FindFirst("name")?.Value ?? user.FindFirst("email")?.Value ?? "Customer";

        _customer = await onboarding.EnsureCustomerAsync(oid, name, ct);
        return _customer;
    }

    public async Task<Guid> IdAsync(CancellationToken ct) => (await GetAsync(ct)).Id;
}
