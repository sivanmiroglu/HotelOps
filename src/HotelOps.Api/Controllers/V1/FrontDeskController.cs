using HotelOps.Application.Features.FrontDesk;
using HotelOps.Application.Features.Reservations;
using HotelOps.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Api.Controllers.V1;

[ApiController]
[Route("api/v1")]
[Produces("application/json")]
[Authorize(Roles = Roles.Groups.FrontOffice)]
public sealed class FrontDeskController(IFrontDeskService frontDesk) : ControllerBase
{
    /// <summary>Bugünün girişleri, çıkışları ve içerideki misafirler.</summary>
    [HttpGet("front-desk/summary")]
    public Task<FrontDeskSummaryDto> Summary([FromQuery] long? hotelId, CancellationToken ct) => frontDesk.GetSummaryAsync(hotelId, ct);

    /// <summary>Room rack: tüm odalar, durumları, içerideki ve bugün gelecek misafir.</summary>
    [HttpGet("front-desk/room-rack")]
    public Task<IReadOnlyList<RoomRackItemDto>> RoomRack([FromQuery] long? hotelId, CancellationToken ct) => frontDesk.GetRoomRackAsync(hotelId, ct);

    [HttpPost("reservations/{id:long}/check-in")]
    public Task<ReservationDto> CheckIn(long id, CheckInRequest? request, CancellationToken ct) =>
        frontDesk.CheckInAsync(id, request ?? new CheckInRequest(), ct);

    /// <summary>Check-out: bakiye 0 olmalı. Fatura döner, oda Dirty olur, temizlik görevi açılır.</summary>
    [HttpPost("reservations/{id:long}/check-out")]
    public Task<InvoiceDto> CheckOut(long id, CancellationToken ct) => frontDesk.CheckOutAsync(id, ct);

    [HttpGet("reservations/{id:long}/folio")]
    public Task<FolioDto> Folio(long id, CancellationToken ct) => frontDesk.GetFolioAsync(id, ct);

    [HttpPost("reservations/{id:long}/charges")]
    public Task<FolioDto> AddCharge(long id, AddChargeRequest request, CancellationToken ct) => frontDesk.AddChargeAsync(id, request, ct);

    [HttpPost("reservations/{id:long}/payments")]
    public Task<FolioDto> AddPayment(long id, PaymentRequest request, CancellationToken ct) => frontDesk.AddPaymentAsync(id, request, ct);

    [HttpPost("reservations/{id:long}/payments/{paymentId:long}/refund")]
    [Authorize(Roles = Roles.Groups.Management)]
    public Task<FolioDto> Refund(long id, long paymentId, RefundRequest request, CancellationToken ct) =>
        frontDesk.RefundAsync(id, paymentId, request, ct);

    [HttpGet("invoices/{id:long}")]
    public Task<InvoiceDto> Invoice(long id, CancellationToken ct) => frontDesk.GetInvoiceAsync(id, ct);
}
