using System.Linq.Expressions;
using HotelOps.Application.Common.Models;
using HotelOps.Domain.Entities;
using HotelOps.Domain.Enums;

namespace HotelOps.Application.Features.Reservations;

public sealed record AvailabilityQuery(long? HotelId, DateOnly CheckIn, DateOnly CheckOut, int Adults = 1, int Children = 0);

public sealed record RateOptionDto(long RatePlanId, string Code, string Name, bool IsRefundable, bool IsAllowed, string? Message,
    decimal? GrandTotal, decimal? RequiredDeposit);

public sealed record AvailabilityDto(long RoomTypeId, string Code, string Name, int MaxAdults, int MaxChildren,
    int TotalRooms, int AvailableRooms, bool FitsCapacity, string CurrencyCode, IReadOnlyList<RateOptionDto> Rates)
{
    public bool IsBookable => FitsCapacity && AvailableRooms > 0;
}

public sealed record ReservationListQuery : PagedQuery
{
    public long? HotelId { get; init; }
    public ReservationStatus? Status { get; init; }
    public long? GuestId { get; init; }
    /// <summary>Bu tarihte konaklaması olanlar (CheckIn ≤ tarih &lt; CheckOut).</summary>
    public DateOnly? StayDate { get; init; }
    public DateOnly? ArrivalDate { get; init; }
    public DateOnly? DepartureDate { get; init; }
}

public sealed record ReservationListItemDto(long Id, string ReservationNumber, long HotelId, long GuestId, string GuestName,
    string RoomTypeName, string? RoomNumber, DateOnly CheckInDate, DateOnly CheckOutDate, int Adults, int Children,
    ReservationStatus Status, decimal GrandTotal, string CurrencyCode)
{
    public int Nights => CheckOutDate.DayNumber - CheckInDate.DayNumber;

    public static readonly Expression<Func<Reservation, ReservationListItemDto>> Projection = r => new ReservationListItemDto(
        r.Id, r.ReservationNumber, r.HotelId, r.GuestId, r.Guest.FirstName + " " + r.Guest.LastName, r.RoomType.Name,
        r.Room != null ? r.Room.RoomNumber : null, r.CheckInDate, r.CheckOutDate, r.Adults, r.Children, r.Status, r.GrandTotal,
        r.CurrencyCode);
}

public sealed record ReservationNightDto(DateOnly StayDate, decimal BaseRate, decimal DiscountAmount, decimal TaxAmount, decimal NetAmount);
public sealed record ReservationGuestDto(long GuestId, string FullName);

public sealed record ReservationDto(
    long Id, string ReservationNumber, long HotelId, string HotelName,
    long GuestId, string GuestName, bool GuestHasCompleteIdentity,
    long RoomTypeId, string RoomTypeName, long RatePlanId, string RatePlanCode, string RatePlanName,
    long? RoomId, string? RoomNumber,
    DateOnly CheckInDate, DateOnly CheckOutDate, int Adults, int Children, ReservationStatus Status,
    string CurrencyCode, decimal SubTotal, decimal DiscountTotal, decimal TaxTotal, decimal GrandTotal,
    decimal RequiredDeposit, decimal CancellationFee,
    string? SpecialRequests, string? CancellationReason,
    DateTime CreatedAt, DateTime? ConfirmedAt, DateTime? CancelledAt, DateTime? CheckedInAt, DateTime? CheckedOutAt,
    IReadOnlyList<ReservationNightDto> Nights, IReadOnlyList<ReservationGuestDto> AdditionalGuests, string RowVersion)
{
    public int NightCount => CheckOutDate.DayNumber - CheckInDate.DayNumber;

    public static readonly Expression<Func<Reservation, ReservationDto>> Projection = r => new ReservationDto(
        r.Id, r.ReservationNumber, r.HotelId, r.Hotel.Name,
        r.GuestId, r.Guest.FirstName + " " + r.Guest.LastName, r.Guest.IdentityType != null && r.Guest.IdentityNumber != null,
        r.RoomTypeId, r.RoomType.Name, r.RatePlanId, r.RatePlan.Code, r.RatePlan.Name,
        r.RoomId, r.Room != null ? r.Room.RoomNumber : null,
        r.CheckInDate, r.CheckOutDate, r.Adults, r.Children, r.Status,
        r.CurrencyCode, r.SubTotal, r.DiscountTotal, r.TaxTotal, r.GrandTotal, r.RequiredDeposit, r.CancellationFee,
        r.SpecialRequests, r.CancellationReason,
        r.CreatedAt, r.ConfirmedAt, r.CancelledAt, r.CheckedInAt, r.CheckedOutAt,
        r.Nights.OrderBy(n => n.StayDate).Select(n => new ReservationNightDto(n.StayDate, n.BaseRate, n.DiscountAmount, n.TaxAmount, n.NetAmount)).ToList(),
        r.Guests.Select(g => new ReservationGuestDto(g.GuestId, g.Guest.FirstName + " " + g.Guest.LastName)).ToList(),
        Convert.ToBase64String(r.RowVersion));
}

public sealed record CreateReservationRequest(
    long GuestId, long RoomTypeId, long RatePlanId, DateOnly CheckInDate, DateOnly CheckOutDate,
    int Adults = 1, int Children = 0, decimal Discount = 0m, string? SpecialRequests = null,
    IReadOnlyList<long>? AdditionalGuestIds = null, long? RoomId = null, bool Confirm = false);

public sealed record UpdateReservationRequest(
    long RoomTypeId, long RatePlanId, DateOnly CheckInDate, DateOnly CheckOutDate,
    int Adults = 1, int Children = 0, decimal Discount = 0m, string? SpecialRequests = null,
    IReadOnlyList<long>? AdditionalGuestIds = null, string? RowVersion = null);

public sealed record CancelReservationRequest(string Reason);

public sealed record AssignRoomRequest(long RoomId);

public sealed record AssignableRoomDto(long Id, string RoomNumber, string? Floor, RoomStatus Status);
