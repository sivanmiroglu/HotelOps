using FluentValidation;
using HotelOps.Application.Common.Exceptions;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Models;
using HotelOps.Application.Common.Security;
using HotelOps.Application.Common.Time;
using HotelOps.Application.Common.Validation;
using HotelOps.Application.Features.Audit;
using HotelOps.Application.Features.Pricing;
using HotelOps.Domain.Common;
using HotelOps.Domain.Entities;
using HotelOps.Domain.Enums;
using HotelOps.Domain.Pricing;
using HotelOps.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelOps.Application.Features.Reservations;

public interface IReservationService
{
    Task<IReadOnlyList<AvailabilityDto>> SearchAvailabilityAsync(AvailabilityQuery query, CancellationToken ct = default);
    Task<PagedResult<ReservationListItemDto>> GetListAsync(ReservationListQuery query, CancellationToken ct = default);
    Task<ReservationDto> GetByIdAsync(long id, CancellationToken ct = default);
    Task<ReservationDto> CreateAsync(CreateReservationRequest request, CancellationToken ct = default);
    Task<ReservationDto> UpdateAsync(long id, UpdateReservationRequest request, CancellationToken ct = default);
    Task<ReservationDto> ConfirmAsync(long id, CancellationToken ct = default);
    Task<ReservationDto> CancelAsync(long id, CancelReservationRequest request, CancellationToken ct = default);
    Task<ReservationDto> MarkNoShowAsync(long id, CancellationToken ct = default);
    Task<ReservationDto> AssignRoomAsync(long id, AssignRoomRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<AssignableRoomDto>> GetAssignableRoomsAsync(long id, CancellationToken ct = default);
}

public sealed class ReservationService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IPricingService pricing,
    IHotelClock clock,
    IInventoryLock inventoryLock,
    IDocumentNumberGenerator numbers,
    IAuditService audit,
    IValidator<CreateReservationRequest> createValidator,
    IValidator<UpdateReservationRequest> updateValidator,
    IValidator<CancelReservationRequest> cancelValidator,
    IValidator<AvailabilityQuery> availabilityValidator,
    ILogger<ReservationService> logger) : IReservationService
{
    public async Task<IReadOnlyList<AvailabilityDto>> SearchAvailabilityAsync(AvailabilityQuery query, CancellationToken ct = default)
    {
        await availabilityValidator.ValidateAndThrowAppAsync(query, ct);
        var hotelId = currentUser.ResolveHotelFilter(query.HotelId)
                      ?? throw new BusinessRuleException("HotelId is required.", "hotel-required");

        var hotel = await db.Hotels.AsNoTracking().FirstOrDefaultAsync(h => h.Id == hotelId, ct)
                    ?? throw new NotFoundException(nameof(Hotel), hotelId);
        var types = await db.RoomTypes.AsNoTracking().Where(t => t.HotelId == hotelId && t.IsActive).OrderBy(t => t.BasePrice).ToListAsync(ct);
        var plans = await db.RatePlans.AsNoTracking().Where(p => p.HotelId == hotelId && p.IsActive).OrderBy(p => p.Code).ToListAsync(ct);
        var inventory = await Inventory.GetAsync(db, hotelId, query.CheckIn, query.CheckOut, ct: ct);

        var result = new List<AvailabilityDto>();
        foreach (var type in types)
        {
            var (total, available) = inventory.GetValueOrDefault(type.Id);
            var fits = type.CanAccommodate(query.Adults, query.Children);
            var rates = new List<RateOptionDto>();
            foreach (var plan in plans)
            {
                try
                {
                    var q = await pricing.QuoteAsync(new PriceQuoteRequest(type.Id, plan.Id, query.CheckIn, query.CheckOut), ct);
                    rates.Add(new RateOptionDto(plan.Id, plan.Code, plan.Name, plan.IsRefundable, true, null, q.GrandTotal, q.RequiredDeposit));
                }
                catch (BusinessRuleException ex)
                {
                    // Örn. NRF min 2 gece: plan listelenir ama seçilemez, nedeni gösterilir.
                    rates.Add(new RateOptionDto(plan.Id, plan.Code, plan.Name, plan.IsRefundable, false, ex.Message, null, null));
                }
            }
            result.Add(new AvailabilityDto(type.Id, type.Code, type.Name, type.MaxAdults, type.MaxChildren, total, available, fits, hotel.CurrencyCode, rates));
        }
        return result;
    }

    public async Task<PagedResult<ReservationListItemDto>> GetListAsync(ReservationListQuery query, CancellationToken ct = default)
    {
        var hotelId = currentUser.ResolveHotelFilter(query.HotelId);
        var list = db.Reservations.AsNoTracking();
        if (hotelId is not null) list = list.Where(r => r.HotelId == hotelId);
        if (query.Status is not null) list = list.Where(r => r.Status == query.Status);
        if (query.GuestId is not null) list = list.Where(r => r.GuestId == query.GuestId || r.Guests.Any(g => g.GuestId == query.GuestId));
        if (query.StayDate is { } day) list = list.Where(r => r.CheckInDate <= day && day < r.CheckOutDate);
        if (query.ArrivalDate is { } arr) list = list.Where(r => r.CheckInDate == arr);
        if (query.DepartureDate is { } dep) list = list.Where(r => r.CheckOutDate == dep);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            list = list.Where(r => r.ReservationNumber.Contains(s) || r.Guest.LastName.Contains(s) || r.Guest.FirstName.Contains(s)
                                   || (r.Guest.FirstName + " " + r.Guest.LastName).Contains(s));
        }

        list = (query.SortBy?.ToLowerInvariant(), query.IsDescending) switch
        {
            ("checkin", true) => list.OrderByDescending(r => r.CheckInDate),
            ("checkin", false) => list.OrderBy(r => r.CheckInDate),
            _ => list.OrderByDescending(r => r.Id),
        };
        return await list.Select(ReservationListItemDto.Projection).ToPagedResultAsync(query, ct);
    }

    public async Task<ReservationDto> GetByIdAsync(long id, CancellationToken ct = default) =>
        await db.Reservations.AsNoTracking().VisibleTo(currentUser).Where(r => r.Id == id)
            .Select(ReservationDto.Projection).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(Reservation), id);

    public async Task<ReservationDto> CreateAsync(CreateReservationRequest request, CancellationToken ct = default)
    {
        await createValidator.ValidateAndThrowAppAsync(request, ct);

        var roomType = await db.RoomTypes.AsNoTracking().VisibleTo(currentUser).Include(t => t.Hotel)
                           .FirstOrDefaultAsync(t => t.Id == request.RoomTypeId && t.IsActive, ct)
                       ?? throw new NotFoundException(nameof(RoomType), request.RoomTypeId);
        var hotelId = roomType.HotelId;

        await EnsureDatesNotPastAsync(hotelId, request.CheckInDate, ct);
        EnsureCapacity(roomType, request.Adults, request.Children);
        EnsureDiscountAllowed(request.Discount);
        await EnsureGuestsExistAsync([request.GuestId, .. request.AdditionalGuestIds ?? []], ct);

        var quote = await pricing.QuoteAsync(new PriceQuoteRequest(roomType.Id, request.RatePlanId, request.CheckInDate, request.CheckOutDate, request.Discount), ct);

        await using var lockHandle = await inventoryLock.AcquireAsync(hotelId, [roomType.Id], ct);

        // Kilit ALINDIKTAN SONRA tekrar kontrol: iki resepsiyonist aynı son odayı aynı anda satamaz.
        var inventory = await Inventory.GetAsync(db, hotelId, request.CheckInDate, request.CheckOutDate, [roomType.Id], ct: ct);
        if (inventory[roomType.Id].Available < 1)
            throw new RoomNotAvailableException($"No '{roomType.Name}' room is available for {request.CheckInDate:yyyy-MM-dd} - {request.CheckOutDate:yyyy-MM-dd}.");

        var reservation = new Reservation
        {
            HotelId = hotelId,
            ReservationNumber = await numbers.NextAsync(DocumentSequence.Reservation, request.CheckInDate.Year, ct),
            GuestId = request.GuestId,
            RoomTypeId = roomType.Id,
            RatePlanId = request.RatePlanId,
            CheckInDate = request.CheckInDate,
            CheckOutDate = request.CheckOutDate,
            Adults = request.Adults,
            Children = request.Children,
            CurrencyCode = roomType.Hotel.CurrencyCode,
            RequiredDeposit = quote.RequiredDeposit,
            SpecialRequests = request.SpecialRequests,
        };
        reservation.ApplyPrice(ToBreakdown(quote));
        SetAdditionalGuests(reservation, request.GuestId, request.AdditionalGuestIds);

        if (request.RoomId is { } roomId)
            await AssignRoomCoreAsync(reservation, roomId, ct);
        if (request.Confirm)
            reservation.Confirm(clock.UtcNow);

        db.Reservations.Add(reservation);
        await db.SaveChangesAsync(ct);
        audit.Add("Created", nameof(Reservation), reservation.Id, hotelId, newValues: Snapshot(reservation));
        await db.SaveChangesAsync(ct);
        await lockHandle.CommitAsync(ct);

        logger.LogInformation("Reservation {ReservationNumber} created for hotel {HotelId}", reservation.ReservationNumber, hotelId);
        return await GetByIdAsync(reservation.Id, ct);
    }

    public async Task<ReservationDto> UpdateAsync(long id, UpdateReservationRequest request, CancellationToken ct = default)
    {
        await updateValidator.ValidateAndThrowAppAsync(request, ct);
        var reservation = await FindTrackedAsync(id, ct, includeChildren: true);
        if (!ReservationStatusTransitions.IsEditable(reservation.Status))
            throw new ReservationStateException($"A {reservation.Status} reservation cannot be modified.");
        if (request.RowVersion is not null)
            db.Entry(reservation).Property(r => r.RowVersion).OriginalValue = Convert.FromBase64String(request.RowVersion);

        var roomType = await db.RoomTypes.AsNoTracking()
                           .FirstOrDefaultAsync(t => t.Id == request.RoomTypeId && t.HotelId == reservation.HotelId && t.IsActive, ct)
                       ?? throw new NotFoundException(nameof(RoomType), request.RoomTypeId);
        if (request.CheckInDate != reservation.CheckInDate)
            await EnsureDatesNotPastAsync(reservation.HotelId, request.CheckInDate, ct);
        EnsureCapacity(roomType, request.Adults, request.Children);
        if (request.Discount != reservation.DiscountTotal)
            EnsureDiscountAllowed(request.Discount);
        await EnsureGuestsExistAsync(request.AdditionalGuestIds ?? [], ct);

        var quote = await pricing.QuoteAsync(new PriceQuoteRequest(roomType.Id, request.RatePlanId, request.CheckInDate, request.CheckOutDate, request.Discount), ct);
        var before = Snapshot(reservation);

        await using var lockHandle = await inventoryLock.AcquireAsync(reservation.HotelId, [reservation.RoomTypeId, roomType.Id], ct);
        var inventory = await Inventory.GetAsync(db, reservation.HotelId, request.CheckInDate, request.CheckOutDate, [roomType.Id], excludeReservationId: id, ct: ct);
        if (inventory[roomType.Id].Available < 1)
            throw new RoomNotAvailableException($"No '{roomType.Name}' room is available for the new dates.");

        // Atanmış oda yeni tarih/tipe uymuyorsa ataması kaldırılır (resepsiyon yeniden atar).
        if (reservation.RoomId is { } roomId && (roomType.Id != reservation.RoomTypeId
            || await Inventory.IsRoomTakenAsync(db, roomId, request.CheckInDate, request.CheckOutDate, id, ct)))
            reservation.RoomId = null;

        reservation.RoomTypeId = roomType.Id;
        reservation.RatePlanId = request.RatePlanId;
        reservation.CheckInDate = request.CheckInDate;
        reservation.CheckOutDate = request.CheckOutDate;
        reservation.Adults = request.Adults;
        reservation.Children = request.Children;
        reservation.SpecialRequests = request.SpecialRequests;
        reservation.RequiredDeposit = quote.RequiredDeposit;
        reservation.ApplyPrice(ToBreakdown(quote));
        SetAdditionalGuests(reservation, reservation.GuestId, request.AdditionalGuestIds);

        audit.Add("Updated", nameof(Reservation), id, reservation.HotelId, before, Snapshot(reservation));
        await db.SaveChangesAsync(ct);
        await lockHandle.CommitAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    public async Task<ReservationDto> ConfirmAsync(long id, CancellationToken ct = default)
    {
        var reservation = await FindTrackedAsync(id, ct);
        var before = reservation.Status;
        reservation.Confirm(clock.UtcNow);
        audit.Add("Confirmed", nameof(Reservation), id, reservation.HotelId, new { Status = before }, new { reservation.Status });
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    public async Task<ReservationDto> CancelAsync(long id, CancelReservationRequest request, CancellationToken ct = default)
    {
        await cancelValidator.ValidateAndThrowAppAsync(request, ct);
        var reservation = await FindTrackedAsync(id, ct, includePlan: true);
        var today = await clock.TodayAsync(reservation.HotelId, ct);
        var daysBefore = reservation.CheckInDate.DayNumber - today.DayNumber;

        // İptal ücreti plan politikasından (Doküman BR-RES-005): ücretsiz süre içindeyse 0, geç iptalde %, NRF'de tamamı.
        var fee = reservation.RatePlan.CalculateCancellationFee(reservation.GrandTotal, daysBefore);
        var before = new { reservation.Status, reservation.RoomId };
        reservation.Cancel(request.Reason.Trim(), fee, clock.UtcNow);

        audit.Add("Cancelled", nameof(Reservation), id, reservation.HotelId, before, new { reservation.Status, reservation.CancellationFee, request.Reason });
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Reservation {ReservationId} cancelled with fee {Fee}", id, fee);
        return await GetByIdAsync(id, ct);
    }

    public async Task<ReservationDto> MarkNoShowAsync(long id, CancellationToken ct = default)
    {
        var reservation = await FindTrackedAsync(id, ct, includePlan: true, includeChildren: true);
        var today = await clock.TodayAsync(reservation.HotelId, ct);
        if (today < reservation.CheckInDate)
            throw new BusinessRuleException("No-show can only be recorded on or after the arrival date.", "no-show-too-early");

        // No-show ücreti: iade edilemez planda tamamı, diğerlerinde ilk gece.
        var fee = reservation.RatePlan.IsRefundable
            ? reservation.Nights.OrderBy(n => n.StayDate).First().NetAmount
            : reservation.GrandTotal;
        reservation.MarkNoShow(fee, clock.UtcNow);

        audit.Add("NoShow", nameof(Reservation), id, reservation.HotelId, null, new { reservation.Status, reservation.CancellationFee });
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    public async Task<ReservationDto> AssignRoomAsync(long id, AssignRoomRequest request, CancellationToken ct = default)
    {
        var reservation = await FindTrackedAsync(id, ct);
        if (!ReservationStatusTransitions.IsEditable(reservation.Status))
            throw new ReservationStateException($"A room cannot be assigned to a {reservation.Status} reservation.");

        await using var lockHandle = await inventoryLock.AcquireAsync(reservation.HotelId, [reservation.RoomTypeId], ct);
        var before = reservation.RoomId;
        await AssignRoomCoreAsync(reservation, request.RoomId, ct);
        audit.Add("RoomAssigned", nameof(Reservation), id, reservation.HotelId, new { RoomId = before }, new { reservation.RoomId });
        await db.SaveChangesAsync(ct);
        await lockHandle.CommitAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    public async Task<IReadOnlyList<AssignableRoomDto>> GetAssignableRoomsAsync(long id, CancellationToken ct = default)
    {
        var r = await db.Reservations.AsNoTracking().VisibleTo(currentUser).FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException(nameof(Reservation), id);

        return await db.Rooms.AsNoTracking()
            .Where(room => room.HotelId == r.HotelId && room.RoomTypeId == r.RoomTypeId && room.IsActive
                           && room.Status != RoomStatus.OutOfService && room.Status != RoomStatus.Maintenance
                           && !db.Reservations.Any(o => o.RoomId == room.Id && o.Id != r.Id
                                                        && ReservationStatusTransitions.Blocking.Contains(o.Status)
                                                        && o.CheckInDate < r.CheckOutDate && r.CheckInDate < o.CheckOutDate))
            .OrderBy(room => room.RoomNumber)
            .Select(room => new AssignableRoomDto(room.Id, room.RoomNumber, room.Floor, room.Status))
            .ToListAsync(ct);
    }

    // ---------------- yardımcılar ----------------

    private async Task AssignRoomCoreAsync(Reservation reservation, long roomId, CancellationToken ct)
    {
        var room = await db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == roomId && r.HotelId == reservation.HotelId, ct)
                   ?? throw new NotFoundException(nameof(Room), roomId);
        if (room.RoomTypeId != reservation.RoomTypeId)
            throw new BusinessRuleException("The room does not belong to the reserved room type.", "room-type-mismatch");
        if (!room.IsSellable)
            throw new BusinessRuleException($"Room {room.RoomNumber} is not sellable ({room.Status}).", "room-not-sellable");
        if (await Inventory.IsRoomTakenAsync(db, roomId, reservation.CheckInDate, reservation.CheckOutDate, reservation.Id == 0 ? null : reservation.Id, ct))
            throw new RoomNotAvailableException($"Room {room.RoomNumber} is already assigned to another reservation for these dates.");
        reservation.RoomId = roomId;
    }

    private async Task<Reservation> FindTrackedAsync(long id, CancellationToken ct, bool includePlan = false, bool includeChildren = false)
    {
        IQueryable<Reservation> q = db.Reservations.VisibleTo(currentUser);
        if (includePlan) q = q.Include(r => r.RatePlan);
        if (includeChildren) q = q.Include(r => r.Nights).Include(r => r.Guests);
        return await q.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException(nameof(Reservation), id);
    }

    private async Task EnsureDatesNotPastAsync(long hotelId, DateOnly checkIn, CancellationToken ct)
    {
        if (checkIn < await clock.TodayAsync(hotelId, ct))
            throw new BusinessRuleException("Check-in date cannot be in the past.", "past-date");
    }

    private static void EnsureCapacity(RoomType type, int adults, int children)
    {
        if (!type.CanAccommodate(adults, children))
            throw new BusinessRuleException($"Room type '{type.Name}' allows at most {type.MaxAdults} adults and {type.MaxChildren} children.", "capacity");
    }

    /// <summary>İndirim yetkisi sadece yönetimde (Doküman: indirim uygulama yetkisi).</summary>
    private void EnsureDiscountAllowed(decimal discount)
    {
        if (discount > 0 && !currentUser.IsInAnyRole(Roles.Admin, Roles.HotelManager))
            throw new ForbiddenException("Only managers can apply a discount.");
    }

    private async Task EnsureGuestsExistAsync(IReadOnlyCollection<long> guestIds, CancellationToken ct)
    {
        var ids = guestIds.Distinct().ToList();
        var found = await db.Guests.CountAsync(g => ids.Contains(g.Id), ct);
        if (found != ids.Count)
            throw new NotFoundException(nameof(Guest), string.Join(",", ids));
    }

    private static void SetAdditionalGuests(Reservation reservation, long primaryGuestId, IReadOnlyList<long>? ids)
    {
        reservation.Guests.Clear();
        foreach (var guestId in (ids ?? []).Where(g => g != primaryGuestId).Distinct())
            reservation.Guests.Add(new ReservationGuest { GuestId = guestId });
    }

    private static PriceBreakdown ToBreakdown(PriceQuoteDto q) => new(q.Nights, q.SubTotal, q.DiscountTotal, q.TaxTotal, q.GrandTotal);

    private static object Snapshot(Reservation r) => new
    {
        r.Status, r.RoomTypeId, r.RatePlanId, r.RoomId, r.CheckInDate, r.CheckOutDate, r.Adults, r.Children, r.GrandTotal
    };
}
