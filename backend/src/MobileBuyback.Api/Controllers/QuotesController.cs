using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Quotes;

namespace MobileBuyback.Api.Controllers;

[ApiController]
[Route("api/quotes")]
public class QuotesController(QuoteService quotes) : ControllerBase
{
    /// <summary>Authoritative price calculation. Nothing is saved.</summary>
    [HttpPost("calculate")]
    [EnableRateLimiting("public-calculate")]
    public async Task<ActionResult<QuoteResponse>> Calculate([FromBody] CalculateQuoteRequest body, CancellationToken ct)
    {
        var computation = await quotes.ComputeAsync(body.VariantId, body.OptionIds, ct);
        return Ok(QuoteService.ToResponse(computation));
    }
}
