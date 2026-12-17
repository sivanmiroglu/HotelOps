using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Features.Guests;
using HotelOps.Application.Features.Pricing;
using HotelOps.Application.Features.Rates;
using HotelOps.Application.Features.Reservations;
using HotelOps.Domain.Common;
using HotelOps.Mvc.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HotelOps.Mvc.Controllers;

[Authorize(Roles = Roles.Groups.FrontOffice)]
public sealed class ReservationsController(
    IReservationService reservations, HotelOps.Application.Features.FrontDesk.IFrontDeskService frontDesk, IPricingService pricing, IGuestService guests, ICurrentUser currentUser, LookupService lookups) : Controller
{
    public async Task<IActionResult> Index([FromQuery] ReservationListQuery query, CancellationToken ct) =>
        View((await reservations.GetListAsync(query, ct), query));

    /// <summary>Adım 1: tarih + kişi sayısı → müsait oda tipleri ve plan fiyatları.</summary>
    public async Task<IActionResult> Availability(long? hotelId, DateOnly? checkIn, DateOnly? checkOut, int adults = 2, int children = 0, CancellationToken ct = default)
    {
        hotelId ??= currentUser.HotelId;
        ViewData["Hotels"] = await lookups.HotelsAsync(hotelId, ct);
        var query = new AvailabilityQuery(hotelId, checkIn ?? DateOnly.FromDateTime(DateTime.Today), checkOut ?? DateOnly.FromDateTime(DateTime.Today).AddDays(1), adults, children);
        IReadOnlyList<AvailabilityDto>? result = null;
        if (checkIn is not null && hotelId is not null)
        {
            try { result = await reservations.SearchAvailabilityAsync(query, ct); }
            catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex)) { }
        }
        return View((query, result));
    }

    /// <summary>Adım 2: misafir seçimi + özet + oluştur.</summary>
    [HttpGet]
    public async Task<IActionResult> Create(long roomTypeId, long ratePlanId, DateOnly checkIn, DateOnly checkOut, int adults = 2, int children = 0,
        long? guestId = null, string? guestSearch = null, CancellationToken ct = default)
    {
        var request = new CreateReservationRequest(guestId ?? 0, roomTypeId, ratePlanId, checkIn, checkOut, adults, children);
        return await CreateViewAsync(request, guestSearch, ct);
    }

    [HttpPost]
    public async Task<IActionResult> Create([Bind(Prefix = "Request")] CreateReservationRequest request, CancellationToken ct)
    {
        try
        {
            var created = await reservations.CreateAsync(request, ct);
            TempData["Success"] = $"{created.ReservationNumber} oluşturuldu.";
            return RedirectToAction(nameof(Details), new { id = created.Id });
        }
        catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex, prefix: "Request"))
        {
            return await CreateViewAsync(request, null, ct);
        }
    }

    public async Task<IActionResult> Details(long id, CancellationToken ct)
    {
        var r = await reservations.GetByIdAsync(id, ct);
        ViewData["Rooms"] = ReservationIsOpen(r)
            ? (await reservations.GetAssignableRoomsAsync(id, ct)).Select(x => new SelectListItem($"{x.RoomNumber} ({x.Status})", x.Id.ToString(), x.Id == r.RoomId)).ToList()
            : new List<SelectListItem>();
        ViewData["Folio"] = await frontDesk.GetFolioAsync(id, ct);
        return View(r);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(long id, CancellationToken ct)
    {
        var r = await reservations.GetByIdAsync(id, ct);
        var request = new UpdateReservationRequest(r.RoomTypeId, r.RatePlanId, r.CheckInDate, r.CheckOutDate, r.Adults, r.Children,
            r.DiscountTotal, r.SpecialRequests, r.AdditionalGuests.Select(g => g.GuestId).ToList(), r.RowVersion);
        return await EditViewAsync(r, request, ct);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(long id, [Bind(Prefix = "Request")] UpdateReservationRequest request, CancellationToken ct)
    {
        try
        {
            await reservations.UpdateAsync(id, request, ct);
            TempData["Success"] = "Rezervasyon güncellendi.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex, prefix: "Request"))
        {
            return await EditViewAsync(await reservations.GetByIdAsync(id, ct), request, ct);
        }
    }

    [HttpPost]
    public Task<IActionResult> Confirm(long id, CancellationToken ct) =>
        RunAsync(id, () => reservations.ConfirmAsync(id, ct), "Rezervasyon onaylandı.");

    [HttpPost]
    public Task<IActionResult> Cancel(long id, string? reason, CancellationToken ct) =>
        RunAsync(id, () => reservations.CancelAsync(id, new CancelReservationRequest(reason ?? ""), ct), "Rezervasyon iptal edildi.");

    [HttpPost]
    public Task<IActionResult> NoShow(long id, CancellationToken ct) =>
        RunAsync(id, () => reservations.MarkNoShowAsync(id, ct), "No-show kaydedildi.");

    [HttpPost]
    public Task<IActionResult> AssignRoom(long id, long roomId, CancellationToken ct) =>
        RunAsync(id, () => reservations.AssignRoomAsync(id, new AssignRoomRequest(roomId), ct), "Oda atandı.");

    // Detay sayfasındaki aksiyon butonları: hata olursa mesajı gösterip detaya döner.
    private async Task<IActionResult> RunAsync(long id, Func<Task> action, string success)
    {
        var errors = new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary();
        try
        {
            await action();
            TempData["Success"] = success;
        }
        catch (Exception ex) when (FormErrors.TryAddTo(errors, ex))
        {
            TempData["Error"] = string.Join(" ", errors.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    private static bool ReservationIsOpen(ReservationDto r) =>
        r.Status is Domain.Enums.ReservationStatus.Pending or Domain.Enums.ReservationStatus.Confirmed;

    private async Task<IActionResult> CreateViewAsync(CreateReservationRequest request, string? guestSearch, CancellationToken ct)
    {
        try { ViewData["Quote"] = await pricing.QuoteAsync(new PriceQuoteRequest(request.RoomTypeId, request.RatePlanId, request.CheckInDate, request.CheckOutDate, request.Discount), ct); }
        catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex)) { }

        var found = await guests.GetListAsync(new GuestListQuery { Search = guestSearch, PageSize = 50 }, ct);
        var items = found.Items.Select(g => new SelectListItem($"{g.FullName} {g.Email}", g.Id.ToString(), g.Id == request.GuestId)).ToList();
        if (request.GuestId > 0 && items.All(i => i.Value != request.GuestId.ToString()))
        {
            var g = await guests.GetByIdAsync(request.GuestId, ct);
            items.Insert(0, new SelectListItem(g.FullName, g.Id.ToString(), true));
        }
        ViewData["Guests"] = items;
        ViewData["GuestSearch"] = guestSearch;
        return View("Create", request);
    }

    private async Task<IActionResult> EditViewAsync(ReservationDto r, UpdateReservationRequest request, CancellationToken ct)
    {
        ViewData["Reservation"] = r;
        ViewData["RoomTypes"] = await lookups.RoomTypesAsync(r.HotelId, request.RoomTypeId, ct);
        ViewData["RatePlans"] = await lookups.RatePlansAsync(r.HotelId, request.RatePlanId, ct);
        return View("Edit", request);
    }
}
