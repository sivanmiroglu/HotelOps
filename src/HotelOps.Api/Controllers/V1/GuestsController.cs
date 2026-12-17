using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.Guests;
using HotelOps.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Api.Controllers.V1;

/// <summary>Misafir yönetimi (Doküman Bölüm 24, FR-006). Kimlik numarası daima maskeli döner.</summary>
[ApiController]
[Route("api/v1/guests")]
[Produces("application/json")]
[Authorize(Roles = Roles.Groups.FrontOffice)]
public sealed class GuestsController(IGuestService guestService) : ControllerBase
{
    /// <summary>Misafir arama/listesi. search: ad, soyad, e-posta, telefon veya tam kimlik no.</summary>
    [HttpGet]
    public async Task<PagedResult<GuestDto>> GetList([FromQuery] GuestListQuery query, CancellationToken ct) =>
        await guestService.GetListAsync(query, ct);

    [HttpGet("{id:long}")]
    [ProducesResponseType<GuestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<GuestDto> Get(long id, CancellationToken ct) => await guestService.GetByIdAsync(id, ct);

    [HttpPost]
    [ProducesResponseType<GuestDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GuestDto>> Create(GuestRequest request, CancellationToken ct)
    {
        var guest = await guestService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = guest.Id }, guest);
    }

    /// <summary>Günceller. identityNumber boş gönderilirse mevcut kimlik numarası korunur.</summary>
    [HttpPut("{id:long}")]
    public async Task<GuestDto> Update(long id, GuestRequest request, CancellationToken ct) =>
        await guestService.UpdateAsync(id, request, ct);

    /// <summary>Soft delete. Sadece yönetim.</summary>
    [HttpDelete("{id:long}")]
    [Authorize(Roles = Roles.Groups.Management)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await guestService.DeleteAsync(id, ct);
        return NoContent();
    }
}
