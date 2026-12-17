using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.Hotels;
using HotelOps.Domain.Common;
using HotelOps.Mvc.Infrastructure;
using HotelOps.Mvc.Models.Inventory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Mvc.Controllers;

/// <summary>/Hotels — Otel yönetimi. Liste yönetim rollerine açık, değişiklik sadece Admin.</summary>
[Authorize(Roles = Roles.Groups.Management)]
public sealed class HotelsController(IHotelService hotelService) : Controller
{
    public async Task<IActionResult> Index([FromQuery] PagedQuery query, CancellationToken ct)
    {
        var result = await hotelService.GetListAsync(query, ct);
        return View(new HotelListViewModel { Result = result, Query = query });
    }

    [HttpGet]
    [Authorize(Roles = Roles.Admin)]
    public IActionResult Create() => View("Form", new HotelFormModel());

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create(HotelFormModel model, CancellationToken ct)
    {
        try
        {
            var hotel = await hotelService.CreateAsync(model.ToRequest(), ct);
            TempData["Success"] = $"{hotel.Name} oluşturuldu.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex))
        {
            return View("Form", model);
        }
    }

    [HttpGet]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(long id, CancellationToken ct) =>
        View("Form", HotelFormModel.From(await hotelService.GetByIdAsync(id, ct)));

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(long id, HotelFormModel model, CancellationToken ct)
    {
        try
        {
            await hotelService.UpdateAsync(id, model.ToRequest(), ct);
            TempData["Success"] = "Otel güncellendi.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex))
        {
            model.Id = id;
            return View("Form", model);
        }
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Deactivate(long id, CancellationToken ct)
    {
        await hotelService.DeactivateAsync(id, ct);
        TempData["Success"] = "Otel pasif hale getirildi.";
        return RedirectToAction(nameof(Index));
    }
}
