using HotelOps.Application.Features.Guests;
using HotelOps.Domain.Common;
using HotelOps.Mvc.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelOps.Mvc.Controllers;

/// <summary>/Guests — misafir listesi, profil, oluştur/düzenle (Doküman 34.7).</summary>
[Authorize(Roles = Roles.Groups.FrontOffice)]
public sealed class GuestsController(IGuestService guestService, HotelOps.Application.Features.Reservations.IReservationService reservations) : Controller
{
    public async Task<IActionResult> Index([FromQuery] GuestListQuery query, CancellationToken ct) =>
        View((await guestService.GetListAsync(query, ct), query));

    public async Task<IActionResult> Details(long id, CancellationToken ct)
    {
        var guest = await guestService.GetByIdAsync(id, ct);
        ViewData["History"] = (await reservations.GetListAsync(new() { GuestId = id, PageSize = 50 }, ct)).Items;
        return View(guest);
    }

    [HttpGet]
    public IActionResult Create() => View("Form", (Id: (long?)null, Request: new GuestRequest("", "", null, null, null, null, null, null, null, null)));

    [HttpPost]
    public async Task<IActionResult> Create([Bind(Prefix = "Request")] GuestRequest request, string? returnUrl, CancellationToken ct)
    {
        try
        {
            var guest = await guestService.CreateAsync(request, ct);
            TempData["Success"] = $"{guest.FullName} oluşturuldu.";
            // Rezervasyon sihirbazından gelindiyse oraya geri dön.
            return Url.IsLocalUrl(returnUrl) ? LocalRedirect($"{returnUrl}&guestId={guest.Id}") : RedirectToAction(nameof(Details), new { id = guest.Id });
        }
        catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex, prefix: "Request"))
        {
            return View("Form", (Id: (long?)null, Request: request));
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(long id, CancellationToken ct)
    {
        var g = await guestService.GetByIdAsync(id, ct);
        // Kimlik numarası forma gelmez (maskeli); boş bırakılırsa mevcut değer korunur.
        var request = new GuestRequest(g.FirstName, g.LastName, g.Email, g.Phone, g.IdentityType, null, g.Nationality, g.BirthDate, g.Address, g.Notes);
        ViewData["MaskedIdentity"] = g.IdentityNumberMasked;
        return View("Form", (Id: (long?)id, Request: request));
    }

    [HttpPost]
    public async Task<IActionResult> Edit(long id, [Bind(Prefix = "Request")] GuestRequest request, CancellationToken ct)
    {
        try
        {
            await guestService.UpdateAsync(id, request, ct);
            TempData["Success"] = "Misafir güncellendi.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex, prefix: "Request"))
        {
            return View("Form", (Id: (long?)id, Request: request));
        }
    }

    [HttpPost]
    [Authorize(Roles = Roles.Groups.Management)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await guestService.DeleteAsync(id, ct);
        TempData["Success"] = "Misafir silindi.";
        return RedirectToAction(nameof(Index));
    }
}
