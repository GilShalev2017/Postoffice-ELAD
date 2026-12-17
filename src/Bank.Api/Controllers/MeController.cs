using Bank.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Bank.Api.Controllers;

[Route("api/v1/me")]
public sealed class MeController(CurrentCustomer me) : ApiControllerBase
{
    /// <summary>The signed-in customer; onboards them on the first call (FR-03).</summary>
    [HttpGet]
    public async Task<ActionResult<MeResponse>> Get(CancellationToken ct)
    {
        var customer = await me.GetAsync(ct);
        return new MeResponse(customer.Id, customer.DisplayName);
    }
}
