using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Features.Rooms;
using HotelOps.Domain.Common;
using HotelOps.Domain.Enums;
using HotelOps.Mvc.Infrastructure;
using HotelOps.Mvc.Models.Inventory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Mvc.Controllers;

/// <summary>/Rooms — Oda listesi, oda oluşturma/düzenleme ve durum değiştirme. Tüm personel görüntüleyebilir.</summary>
public sealed class RoomsController(
    IRoomService roomService,
    LookupService lookups,
    ICurrentUser currentUser) : Controller
{
    public async Task<IActionResult> Index([FromQuery] RoomListQuery query, CancellationToken ct)
    {
        var result = await roomService.GetListAsync(query, ct);
        var hotelForTypes = query.HotelId ?? currentUser.HotelId;

        return View(new RoomListViewModel
        {
            Result = result,
            Query = query,
            Hotels = await lookups.HotelsAsync(query.HotelId, ct),
            RoomTypes = await lookups.RoomTypesAsync(hotelForTypes, query.RoomTypeId, ct),
            AllowedTransitions = roomService.GetAllowedManualTransitions,
        });
    }

    [HttpGet]
    [Authorize(Roles = Roles.Groups.Management)]
    public async Task<IActionResult> Create(long? hotelId, CancellationToken ct)
    {
        var model = new RoomFormModel { HotelId = hotelId ?? currentUser.HotelId ?? 0 };
        await FillLookupsAsync(model, ct);
        return View("Form", model);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Groups.Management)]
    public async Task<IActionResult> Create(RoomFormModel model, CancellationToken ct)
    {
        try
        {
            var room = await roomService.CreateAsync(model.ToCreateRequest(), ct);
            TempData["Success"] = $"Oda {room.RoomNumber} oluşturuldu.";
            return RedirectToAction(nameof(Index), new { hotelId = room.HotelId });
        }
        catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex))
        {
            await FillLookupsAsync(model, ct);
            return View("Form", model);
        }
    }

    [HttpGet]
    [Authorize(Roles = Roles.Groups.Management)]
    public async Task<IActionResult> Edit(long id, CancellationToken ct)
    {
        var model = RoomFormModel.From(await roomService.GetByIdAsync(id, ct));
        await FillLookupsAsync(model, ct);
        return View("Form", model);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Groups.Management)]
    public async Task<IActionResult> Edit(long id, RoomFormModel model, CancellationToken ct)
    {
        try
        {
            var room = await roomService.UpdateAsync(id, model.ToUpdateRequest(), ct);
            TempData["Success"] = $"Oda {room.RoomNumber} güncellendi.";
            return RedirectToAction(nameof(Index), new { hotelId = room.HotelId });
        }
        catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex))
        {
            model.Id = id;
            await FillLookupsAsync(model, ct);
            return View("Form", model);
        }
    }

    /// <summary>Oda listesindeki durum butonları buraya POST eder.</summary>
    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.HotelManager},{Roles.HousekeepingStaff},{Roles.MaintenanceStaff}")]
    public async Task<IActionResult> ChangeStatus(long id, RoomStatus status, string? rowVersion, string? returnUrl, CancellationToken ct)
    {
        try
        {
            var room = await roomService.ChangeStatusAsync(id, new ChangeRoomStatusRequest(status, rowVersion), ct);
            TempData["Success"] = $"Oda {room.RoomNumber} artık {room.Status}.";
        }
        catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex))
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
        }

        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Index));
    }

    private async Task FillLookupsAsync(RoomFormModel model, CancellationToken ct)
    {
        model.Hotels = await lookups.HotelsAsync(model.HotelId, ct);
        model.RoomTypes = await lookups.RoomTypesAsync(model.HotelId == 0 ? null : model.HotelId, model.RoomTypeId, ct);
    }
}
