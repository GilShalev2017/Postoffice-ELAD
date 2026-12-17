using Bank.Api.Services;
using Bank.Api.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Bank.Api.Controllers;

[Route("api/v1/recipients")]
public sealed class RecipientsController(CurrentCustomer me, TransferService transfers) : ApiControllerBase
{
    /// <summary>Masked name and currency for an account number, before confirming a transfer (FR-32).</summary>
    [HttpGet("lookup")]
    [EnableRateLimiting(RateLimitPolicies.Lookup)]
    [ProducesResponseType<RecipientView>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Lookup([FromQuery] string? accountNumber, CancellationToken ct)
    {
        await me.GetAsync(ct);

        return await transfers.LookupRecipientAsync(accountNumber, ct) switch
        {
            RecipientLookupResult.Found found => Ok(found.Recipient),
            RecipientLookupResult.Invalid => ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["accountNumber"] = ["Account number is not valid. Check the digits."],
            })),
            _ => Problem(statusCode: StatusCodes.Status404NotFound, title: "Account not found or not eligible."),
        };
    }
}
