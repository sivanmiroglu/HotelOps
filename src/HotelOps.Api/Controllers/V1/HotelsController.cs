using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.Hotels;
using HotelOps.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Api.Controllers.V1;

/// <summary>Otel yönetimi (Doküman Bölüm 21, FR-003).</summary>
[ApiController]
[Route("api/v1/hotels")]
[Produces("application/json")]
public sealed class HotelsController(IHotelService hotelService) : ControllerBase
{
    /// <summary>Otelleri listeler. Admin tüm otelleri, diğer kullanıcılar sadece kendi otelini görür.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<HotelDto>>(StatusCodes.Status200OK)]
    public async Task<PagedResult<HotelDto>> GetList([FromQuery] PagedQuery query, CancellationToken ct) =>
        await hotelService.GetListAsync(query, ct);

    /// <summary>Otel detayı.</summary>
    [HttpGet("{id:long}")]
    [ProducesResponseType<HotelDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<HotelDto> Get(long id, CancellationToken ct) =>
        await hotelService.GetByIdAsync(id, ct);

    /// <summary>Yeni otel oluşturur. Sadece Admin.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType<HotelDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<HotelDto>> Create(HotelRequest request, CancellationToken ct)
    {
        var hotel = await hotelService.CreateAsync(request, ct);
        // 201 Created + Location header: yeni kaynağın adresi (Doküman Bölüm 31).
        return CreatedAtAction(nameof(Get), new { id = hotel.Id }, hotel);
    }

    /// <summary>Oteli günceller. Sadece Admin.</summary>
    [HttpPut("{id:long}")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType<HotelDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<HotelDto> Update(long id, HotelRequest request, CancellationToken ct) =>
        await hotelService.UpdateAsync(id, request, ct);

    /// <summary>Oteli pasif hale getirir (fiziksel silme yapılmaz). Sadece Admin.</summary>
    [HttpDelete("{id:long}")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(long id, CancellationToken ct)
    {
        await hotelService.DeactivateAsync(id, ct);
        return NoContent();
    }
}
