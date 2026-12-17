using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Security;
using HotelOps.Mvc.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HotelOps.Mvc.Controllers;

/// <summary>
/// Şimdilik karşılama ekranı. Doluluk, gelir vb. kartlar Sprint 10'da IReportingService ile doldurulacak.
/// </summary>
public sealed class DashboardController(ICurrentUser currentUser, IApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        string? hotelName = null;
        if (currentUser.HotelId is { } hotelId)
        {
            hotelName = await db.Hotels
                .AsNoTracking()
                .Where(h => h.Id == hotelId)
                .Select(h => h.Name)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return View(new DashboardViewModel
        {
            FullName = User.FindFirst(HotelOpsClaimTypes.FullName)?.Value ?? currentUser.Email ?? "-",
            Roles = currentUser.Roles,
            HotelName = hotelName,
        });
    }
}
