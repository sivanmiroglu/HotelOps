using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Features.Rates;
using HotelOps.Domain.Common;
using HotelOps.Mvc.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Mvc.Controllers;

/// <summary>/Rates — fiyat planları ve günlük fiyat takvimi.</summary>
[Authorize(Roles = Roles.Groups.Management)]
public sealed class RatesController(IRatePlanService rateService, LookupService lookups, ICurrentUser currentUser) : Controller
{
    public async Task<IActionResult> Index([FromQuery] RatePlanListQuery query, CancellationToken ct)
    {
        ViewData["Hotels"] = await lookups.HotelsAsync(query.HotelId, ct);
        return View((await rateService.GetListAsync(query with { PageSize = 100 }, ct), query));
    }

    [HttpGet]
    public async Task<IActionResult> Create(long? hotelId, CancellationToken ct)
    {
        ViewData["Hotels"] = await lookups.HotelsAsync(hotelId, ct);
        return View("Form", (Id: (long?)null, Request: new RatePlanRequest(hotelId ?? currentUser.HotelId ?? 0, "", "", null, null, true, 1, 0m, 0m, 1, null)));
    }

    [HttpPost]
    public async Task<IActionResult> Create([Bind(Prefix = "Request")] RatePlanRequest request, CancellationToken ct)
    {
        try
        {
            await rateService.CreateAsync(request, ct);
            TempData["Success"] = "Fiyat planı oluşturuldu.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex, "Request"))
        {
            ViewData["Hotels"] = await lookups.HotelsAsync(request.HotelId, ct);
            return View("Form", (Id: (long?)null, Request: request));
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(long id, CancellationToken ct)
    {
        var p = await rateService.GetByIdAsync(id, ct);
        ViewData["Hotels"] = await lookups.HotelsAsync(p.HotelId, ct);
        return View("Form", (Id: (long?)id, Request: new RatePlanRequest(p.HotelId, p.Name, p.Code, p.Description, p.CancellationPolicy,
            p.IsRefundable, p.FreeCancellationDays, p.LateCancellationFeePercent, p.RequiredDepositPercent, p.MinimumStay, p.MaximumStay, p.IsActive)));
    }

    [HttpPost]
    public async Task<IActionResult> Edit(long id, [Bind(Prefix = "Request")] RatePlanRequest request, CancellationToken ct)
    {
        try
        {
            await rateService.UpdateAsync(id, request, ct);
            TempData["Success"] = "Fiyat planı güncellendi.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex, "Request"))
        {
            ViewData["Hotels"] = await lookups.HotelsAsync(request.HotelId, ct);
            return View("Form", (Id: (long?)id, Request: request));
        }
    }

    /// <summary>Fiyat takvimi: bir oda tipi için seçili aydaki günlük fiyatlar + toplu fiyat formu.</summary>
    [HttpGet]
    public async Task<IActionResult> Prices(long id, long? roomTypeId, DateOnly? month, CancellationToken ct)
    {
        var plan = await rateService.GetByIdAsync(id, ct);
        var roomTypes = await lookups.RoomTypesAsync(plan.HotelId, roomTypeId, ct);
        var selectedType = roomTypeId ?? (roomTypes.Count > 0 ? long.Parse(roomTypes[0].Value) : 0);
        var start = month is { } m ? new DateOnly(m.Year, m.Month, 1) : DateOnly.FromDateTime(DateTime.Today);
        var prices = selectedType == 0 ? [] : await rateService.GetPricesAsync(id, selectedType, start, start.AddDays(34), ct);

        ViewData["RoomTypes"] = roomTypes;
        return View((Plan: plan, RoomTypeId: selectedType, Start: start, Prices: prices));
    }

    [HttpPost]
    public async Task<IActionResult> SetPrices(long id, SetPricesRequest request, CancellationToken ct)
    {
        try
        {
            var count = await rateService.SetPricesAsync(id, request, ct);
            TempData["Success"] = $"{count} günün fiyatı {request.Price:N2} olarak güncellendi.";
        }
        catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex))
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
        }
        return RedirectToAction(nameof(Prices), new { id, roomTypeId = request.RoomTypeId, month = request.From.ToString("yyyy-MM-dd") });
    }
}
