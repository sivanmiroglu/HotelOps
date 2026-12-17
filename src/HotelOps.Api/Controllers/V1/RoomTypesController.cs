using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.RoomTypes;
using HotelOps.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Api.Controllers.V1;

/// <summary>Oda tipi yönetimi (Doküman Bölüm 22, FR-004).</summary>
[ApiController]
[Route("api/v1/room-types")]
[Produces("application/json")]
public sealed class RoomTypesController(IRoomTypeService roomTypeService) : ControllerBase
{
    /// <summary>Oda tiplerini listeler. Admin dışındaki kullanıcılar sadece kendi otelini görür.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<RoomTypeDto>>(StatusCodes.Status200OK)]
    public async Task<PagedResult<RoomTypeDto>> GetList([FromQuery] RoomTypeListQuery query, CancellationToken ct) =>
        await roomTypeService.GetListAsync(query, ct);

    [HttpGet("{id:long}")]
    [ProducesResponseType<RoomTypeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<RoomTypeDto> Get(long id, CancellationToken ct) =>
        await roomTypeService.GetByIdAsync(id, ct);

    /// <summary>Oda tipi oluşturur. Admin veya HotelManager (kendi oteli için).</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Groups.Management)]
    [ProducesResponseType<RoomTypeDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoomTypeDto>> Create(CreateRoomTypeRequest request, CancellationToken ct)
    {
        var roomType = await roomTypeService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = roomType.Id }, roomType);
    }

    [HttpPut("{id:long}")]
    [Authorize(Roles = Roles.Groups.Management)]
    [ProducesResponseType<RoomTypeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<RoomTypeDto> Update(long id, UpdateRoomTypeRequest request, CancellationToken ct) =>
        await roomTypeService.UpdateAsync(id, request, ct);

    /// <summary>Oda tipini pasif yapar. Aktif odası varsa 400 döner.</summary>
    [HttpDelete("{id:long}")]
    [Authorize(Roles = Roles.Groups.Management)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(long id, CancellationToken ct)
    {
        await roomTypeService.DeactivateAsync(id, ct);
        return NoContent();
    }
}
