using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Security;
using HotelOps.Application.Features.Reports;
using HotelOps.Mvc.Infrastructure;
using HotelOps.Mvc.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HotelOps.Mvc.Controllers;

public sealed class DashboardController(ICurrentUser currentUser, IApplicationDbContext db, IReportService reports, LookupService lookups) : Controller
{
    public async Task<IActionResult> Index(long? hotelId, CancellationToken cancellationToken)
    {
        // Admin'in oteli yok: seçilen (yoksa ilk aktif) otelin KPI'ları gösterilir.
        var selected = currentUser.HotelId ?? hotelId
            ?? await db.Hotels.Where(h => h.IsActive).OrderBy(h => h.Id).Select(h => (long?)h.Id).FirstOrDefaultAsync(cancellationToken);
        ViewData["Hotels"] = await lookups.HotelsAsync(selected, cancellationToken);

        return View(new DashboardViewModel
        {
            FullName = User.FindFirst(HotelOpsClaimTypes.FullName)?.Value ?? currentUser.Email ?? "-",
            Roles = currentUser.Roles,
            HotelId = selected,
            Kpi = selected is null ? null : await reports.GetDashboardAsync(selected, cancellationToken),
        });
    }
}
