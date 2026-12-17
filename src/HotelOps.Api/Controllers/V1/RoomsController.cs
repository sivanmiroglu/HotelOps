using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.Rooms;
using HotelOps.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Api.Controllers.V1;

/// <summary>Oda yönetimi (Doküman Bölüm 23, FR-005).</summary>
[ApiController]
[Route("api/v1/rooms")]
[Produces("application/json")]
public sealed class RoomsController(IRoomService roomService) : ControllerBase
{
    /// <summary>Oda listesi. Filtre: hotelId, roomTypeId, status, floor, search.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<RoomDto>>(StatusCodes.Status200OK)]
    public async Task<PagedResult<RoomDto>> GetList([FromQuery] RoomListQuery query, CancellationToken ct) =>
        await roomService.GetListAsync(query, ct);

    [HttpGet("{id:long}")]
    [ProducesResponseType<RoomDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<RoomDto> Get(long id, CancellationToken ct) =>
        await roomService.GetByIdAsync(id, ct);

    /// <summary>Oda oluşturur. Admin veya HotelManager.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Groups.Management)]
    [ProducesResponseType<RoomDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoomDto>> Create(CreateRoomRequest request, CancellationToken ct)
    {
        var room = await roomService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = room.Id }, room);
    }

    /// <summary>Odayı günceller. Okurken aldığınız rowVersion gönderilmelidir; arada değiştiyse 409.</summary>
    [HttpPut("{id:long}")]
    [Authorize(Roles = Roles.Groups.Management)]
    [ProducesResponseType<RoomDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<RoomDto> Update(long id, UpdateRoomRequest request, CancellationToken ct) =>
        await roomService.UpdateAsync(id, request, ct);

    /// <summary>
    /// Oda durumunu değiştirir. Geçiş oda durum makinesine ve kullanıcının rolüne uygun olmalıdır.
    /// Occupied ve Dirty elle verilemez (check-in / check-out ile değişir).
    /// </summary>
    [HttpPatch("{id:long}/status")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.HotelManager},{Roles.HousekeepingStaff},{Roles.MaintenanceStaff}")]
    [ProducesResponseType<RoomDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<RoomDto> ChangeStatus(long id, ChangeRoomStatusRequest request, CancellationToken ct) =>
        await roomService.ChangeStatusAsync(id, request, ct);
}
