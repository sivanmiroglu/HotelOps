using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.Reservations;
using HotelOps.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Api.Controllers.V1;

[ApiController]
[Route("api/v1")]
[Produces("application/json")]
[Authorize(Roles = Roles.Groups.FrontOffice)]
public sealed class ReservationsController(IReservationService reservations) : ControllerBase
{
    /// <summary>Müsaitlik arama: oda tipi başına müsait oda sayısı ve plan bazında toplam fiyat.</summary>
    [HttpGet("availability")]
    public Task<IReadOnlyList<AvailabilityDto>> Availability([FromQuery] AvailabilityQuery query, CancellationToken ct) =>
        reservations.SearchAvailabilityAsync(query, ct);

    [HttpGet("reservations")]
    public Task<PagedResult<ReservationListItemDto>> GetList([FromQuery] ReservationListQuery query, CancellationToken ct) =>
        reservations.GetListAsync(query, ct);

    [HttpGet("reservations/{id:long}")]
    [ProducesResponseType<ReservationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ReservationDto> Get(long id, CancellationToken ct) => reservations.GetByIdAsync(id, ct);

    [HttpPost("reservations")]
    [ProducesResponseType<ReservationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReservationDto>> Create(CreateReservationRequest request, CancellationToken ct)
    {
        var created = await reservations.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("reservations/{id:long}")]
    public Task<ReservationDto> Update(long id, UpdateReservationRequest request, CancellationToken ct) =>
        reservations.UpdateAsync(id, request, ct);

    [HttpPost("reservations/{id:long}/confirm")]
    public Task<ReservationDto> Confirm(long id, CancellationToken ct) => reservations.ConfirmAsync(id, ct);

    [HttpPost("reservations/{id:long}/cancel")]
    public Task<ReservationDto> Cancel(long id, CancelReservationRequest request, CancellationToken ct) =>
        reservations.CancelAsync(id, request, ct);

    [HttpPost("reservations/{id:long}/no-show")]
    public Task<ReservationDto> NoShow(long id, CancellationToken ct) => reservations.MarkNoShowAsync(id, ct);

    [HttpGet("reservations/{id:long}/assignable-rooms")]
    public Task<IReadOnlyList<AssignableRoomDto>> AssignableRooms(long id, CancellationToken ct) =>
        reservations.GetAssignableRoomsAsync(id, ct);

    [HttpPost("reservations/{id:long}/assign-room")]
    public Task<ReservationDto> AssignRoom(long id, AssignRoomRequest request, CancellationToken ct) =>
        reservations.AssignRoomAsync(id, request, ct);

    /// <summary>Misafirin konaklama geçmişi.</summary>
    [HttpGet("guests/{guestId:long}/reservations")]
    public Task<PagedResult<ReservationListItemDto>> GuestHistory(long guestId, [FromQuery] PagedQuery paging, CancellationToken ct) =>
        reservations.GetListAsync(new ReservationListQuery { GuestId = guestId, PageNumber = paging.PageNumber, PageSize = paging.PageSize }, ct);
}
