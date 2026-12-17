using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Features.RoomTypes;
using HotelOps.Domain.Common;
using HotelOps.Mvc.Infrastructure;
using HotelOps.Mvc.Models.Inventory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Mvc.Controllers;

/// <summary>/RoomTypes — Oda tipleri. Resepsiyon görüntüler, yönetim düzenler.</summary>
[Authorize(Roles = Roles.Groups.FrontOffice)]
public sealed class RoomTypesController(
    IRoomTypeService roomTypeService,
    LookupService lookups,
    ICurrentUser currentUser) : Controller
{
    public async Task<IActionResult> Index([FromQuery] RoomTypeListQuery query, CancellationToken ct)
    {
        var result = await roomTypeService.GetListAsync(query, ct);
        return View(new RoomTypeListViewModel
        {
            Result = result,
            Query = query,
            Hotels = await lookups.HotelsAsync(query.HotelId, ct),
        });
    }

    [HttpGet]
    [Authorize(Roles = Roles.Groups.Management)]
    public async Task<IActionResult> Create(long? hotelId, CancellationToken ct)
    {
        var model = new RoomTypeFormModel { HotelId = hotelId ?? currentUser.HotelId ?? 0 };
        model.Hotels = await lookups.HotelsAsync(model.HotelId, ct);
        return View("Form", model);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Groups.Management)]
    public async Task<IActionResult> Create(RoomTypeFormModel model, CancellationToken ct)
    {
        try
        {
            var created = await roomTypeService.CreateAsync(model.ToCreateRequest(), ct);
            TempData["Success"] = $"{created.Name} oda tipi oluşturuldu.";
            return RedirectToAction(nameof(Index), new { hotelId = created.HotelId });
        }
        catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex))
        {
            model.Hotels = await lookups.HotelsAsync(model.HotelId, ct);
            return View("Form", model);
        }
    }

    [HttpGet]
    [Authorize(Roles = Roles.Groups.Management)]
    public async Task<IActionResult> Edit(long id, CancellationToken ct)
    {
        var model = RoomTypeFormModel.From(await roomTypeService.GetByIdAsync(id, ct));
        model.Hotels = await lookups.HotelsAsync(model.HotelId, ct);
        return View("Form", model);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Groups.Management)]
    public async Task<IActionResult> Edit(long id, RoomTypeFormModel model, CancellationToken ct)
    {
        try
        {
            var updated = await roomTypeService.UpdateAsync(id, model.ToUpdateRequest(), ct);
            TempData["Success"] = "Oda tipi güncellendi.";
            return RedirectToAction(nameof(Index), new { hotelId = updated.HotelId });
        }
        catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex))
        {
            model.Id = id;
            model.Hotels = await lookups.HotelsAsync(model.HotelId, ct);
            return View("Form", model);
        }
    }
}
