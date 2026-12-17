using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.Rates;
using HotelOps.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Api.Controllers.V1;

/// <summary>Fiyat planları ve tarih bazlı fiyatlar (FR-013, FR-014).</summary>
[ApiController]
[Route("api/v1/rate-plans")]
[Produces("application/json")]
[Authorize(Roles = Roles.Groups.FrontOffice)]
public sealed class RatePlansController(IRatePlanService ratePlanService) : ControllerBase
{
    [HttpGet]
    public async Task<PagedResult<RatePlanDto>> GetList([FromQuery] RatePlanListQuery query, CancellationToken ct) =>
        await ratePlanService.GetListAsync(query, ct);

    [HttpGet("{id:long}")]
    public async Task<RatePlanDto> Get(long id, CancellationToken ct) => await ratePlanService.GetByIdAsync(id, ct);

    [HttpPost]
    [Authorize(Roles = Roles.Groups.Management)]
    [ProducesResponseType<RatePlanDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<RatePlanDto>> Create(RatePlanRequest request, CancellationToken ct)
    {
        var plan = await ratePlanService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = plan.Id }, plan);
    }

    [HttpPut("{id:long}")]
    [Authorize(Roles = Roles.Groups.Management)]
    public async Task<RatePlanDto> Update(long id, RatePlanRequest request, CancellationToken ct) =>
        await ratePlanService.UpdateAsync(id, request, ct);

    [HttpDelete("{id:long}")]
    [Authorize(Roles = Roles.Groups.Management)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Deactivate(long id, CancellationToken ct)
    {
        await ratePlanService.DeactivateAsync(id, ct);
        return NoContent();
    }

    /// <summary>Günlük fiyatlar. Özel fiyat yoksa oda tipinin taban fiyatı döner (isOverride=false).</summary>
    [HttpGet("{id:long}/prices")]
    public async Task<IReadOnlyList<DailyPriceDto>> GetPrices(long id, [FromQuery] long roomTypeId, [FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) =>
        await ratePlanService.GetPricesAsync(id, roomTypeId, from, to, ct);

    /// <summary>Tarih aralığına toplu fiyat yazar (upsert). Mevcut rezervasyonların fiyatı değişmez.</summary>
    [HttpPut("{id:long}/prices")]
    [Authorize(Roles = Roles.Groups.Management)]
    public async Task<IActionResult> SetPrices(long id, SetPricesRequest request, CancellationToken ct)
    {
        var count = await ratePlanService.SetPricesAsync(id, request, ct);
        return Ok(new { updatedDays = count });
    }
}
