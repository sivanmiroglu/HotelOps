using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Security;
using HotelOps.Application.Features.Operations;
using HotelOps.Application.Features.Reports;
using HotelOps.Domain.Common;
using HotelOps.Mvc.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HotelOps.Mvc.Controllers;

/// <summary>Liste ekranlarındaki aksiyon butonları için ortak yardımcı: hata olursa mesaj gösterip listeye döner.</summary>
public abstract class ActionController : Controller
{
    protected async Task<IActionResult> RunAsync(Func<Task> action, string success, string redirectAction = "Index")
    {
        var errors = new ModelStateDictionary();
        try
        {
            await action();
            TempData["Success"] = success;
        }
        catch (Exception ex) when (FormErrors.TryAddTo(errors, ex))
        {
            TempData["Error"] = string.Join(" ", errors.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
        }
        return Url.IsLocalUrl(Request.Headers.Referer.ToString()) ? Redirect(Request.Headers.Referer.ToString()) : RedirectToAction(redirectAction);
    }

    protected async Task<List<SelectListItem>> RoomsAsync(IApplicationDbContext db, ICurrentUser user, CancellationToken ct)
    {
        var hotelId = user.HotelId;
        return await db.Rooms.AsNoTracking().Where(r => hotelId == null || r.HotelId == hotelId).OrderBy(r => r.HotelId).ThenBy(r => r.RoomNumber)
            .Select(r => new SelectListItem(r.Hotel.Code + " · " + r.RoomNumber + " (" + r.Status + ")", r.Id.ToString())).ToListAsync(ct);
    }
}

[Authorize(Roles = $"{Roles.Admin},{Roles.HotelManager},{Roles.HousekeepingStaff},{Roles.Receptionist}")]
public sealed class HousekeepingController(IHousekeepingService housekeeping, IUserDirectory users, IApplicationDbContext db, ICurrentUser currentUser) : ActionController
{
    public async Task<IActionResult> Index([FromQuery] HousekeepingTaskQuery query, CancellationToken ct)
    {
        if (currentUser.IsInAnyRole(Roles.Admin, Roles.HotelManager))
        {
            ViewData["Staff"] = currentUser.HotelId is { } h
                ? (await users.GetHotelUsersInRoleAsync(h, Roles.HousekeepingStaff, ct)).Select(u => new SelectListItem(u.FullName, u.Id)).ToList()
                : new List<SelectListItem>();
            ViewData["Rooms"] = await RoomsAsync(db, currentUser, ct);
        }
        return View((await housekeeping.GetListAsync(query, ct), query));
    }

    [HttpPost, Authorize(Roles = Roles.Groups.Management)]
    public Task<IActionResult> Create(long roomId, HotelOps.Domain.Enums.HousekeepingTaskType type, int priority, string? notes, CancellationToken ct) =>
        RunAsync(() => housekeeping.CreateAsync(new CreateHousekeepingTaskRequest(roomId, type, priority, notes), ct), "Görev oluşturuldu.");

    [HttpPost, Authorize(Roles = Roles.Groups.Management)]
    public Task<IActionResult> Assign(long id, string? userId, CancellationToken ct) =>
        RunAsync(() => housekeeping.AssignAsync(id, new AssignTaskRequest(userId), ct), "Görev atandı.");

    [HttpPost]
    public Task<IActionResult> Start(long id, CancellationToken ct) => RunAsync(() => housekeeping.StartAsync(id, ct), "Temizlik başladı.");

    [HttpPost]
    public Task<IActionResult> Complete(long id, CancellationToken ct) => RunAsync(() => housekeeping.CompleteAsync(id, ct), "Oda hazır.");

    [HttpPost, Authorize(Roles = Roles.Groups.Management)]
    public Task<IActionResult> Cancel(long id, CancellationToken ct) => RunAsync(() => housekeeping.CancelAsync(id, ct), "Görev iptal edildi.");
}

[Authorize]
public sealed class MaintenanceController(IMaintenanceService maintenance, IApplicationDbContext db, ICurrentUser currentUser) : ActionController
{
    public async Task<IActionResult> Index([FromQuery] MaintenanceTicketQuery query, CancellationToken ct)
    {
        ViewData["Rooms"] = await RoomsAsync(db, currentUser, ct);
        return View((await maintenance.GetListAsync(query, ct), query));
    }

    [HttpPost]
    public Task<IActionResult> Create(long roomId, string? title, string? description, int priority, bool blocksRoom, CancellationToken ct) =>
        RunAsync(() => maintenance.CreateAsync(new CreateMaintenanceTicketRequest(roomId, title ?? "", description, priority, blocksRoom), ct), "Arıza kaydı açıldı.");

    [HttpPost]
    public Task<IActionResult> Start(long id, CancellationToken ct) => RunAsync(() => maintenance.StartAsync(id, ct), "Bakım başladı.");

    [HttpPost]
    public Task<IActionResult> Resolve(long id, string? notes, CancellationToken ct) =>
        RunAsync(() => maintenance.ResolveAsync(id, new ResolveTicketRequest(notes), ct), "Arıza çözüldü, oda hazır.");

    [HttpPost, Authorize(Roles = Roles.Groups.Management)]
    public Task<IActionResult> Cancel(long id, CancellationToken ct) => RunAsync(() => maintenance.CancelAsync(id, ct), "Kayıt iptal edildi.");
}

[Authorize(Roles = Roles.Groups.Management)]
public sealed class ReportsController(IReportService reports, ICurrentUser currentUser, LookupService lookups) : Controller
{
    public async Task<IActionResult> Index(long? hotelId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        hotelId ??= currentUser.HotelId;
        var today = DateOnly.FromDateTime(DateTime.Today);
        var query = new ReportQuery(hotelId, from ?? today.AddDays(-30), to ?? today.AddDays(30));
        ViewData["Hotels"] = await lookups.HotelsAsync(hotelId, ct);
        ReportDto? report = null;
        if (hotelId is not null)
        {
            try { report = await reports.GetReportAsync(query, ct); }
            catch (Exception ex) when (FormErrors.TryAddTo(ModelState, ex)) { }
        }
        return View((query, report));
    }
}
