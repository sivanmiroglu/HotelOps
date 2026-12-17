using HotelOps.Application.Features.Pricing;
using HotelOps.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Api.Controllers.V1;

/// <summary>Fiyat teklifi: gece gece fiyat, indirim, vergi ve toplam (Doküman Bölüm 10).</summary>
[ApiController]
[Route("api/v1/pricing")]
[Produces("application/json")]
[Authorize(Roles = Roles.Groups.FrontOffice)]
public sealed class PricingController(IPricingService pricingService) : ControllerBase
{
    /// <summary>Örnek: /api/v1/pricing/quote?roomTypeId=1&amp;ratePlanId=1&amp;checkIn=2026-10-10&amp;checkOut=2026-10-13</summary>
    [HttpGet("quote")]
    public async Task<PriceQuoteDto> Quote([FromQuery] PriceQuoteRequest request, CancellationToken ct) =>
        await pricingService.QuoteAsync(request, ct);
}
