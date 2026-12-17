using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Security;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HotelOps.Mvc.Infrastructure;

/// <summary>Formlardaki açılır listeler (dropdown) için veri. Kullanıcının görebildiği otellerle sınırlıdır.</summary>
public sealed class LookupService(IApplicationDbContext db, ICurrentUser currentUser)
{
    public async Task<List<SelectListItem>> HotelsAsync(long? selected, CancellationToken ct)
    {
        var hotels = db.Hotels.AsNoTracking().Where(h => h.IsActive);
        if (!currentUser.IsAdmin())
        {
            var own = currentUser.HotelId ?? -1;
            hotels = hotels.Where(h => h.Id == own);
        }

        return await hotels.OrderBy(h => h.Name)
            .Select(h => new SelectListItem(h.Name, h.Id.ToString(), h.Id == selected))
            .ToListAsync(ct);
    }

    public async Task<List<SelectListItem>> RoomTypesAsync(long? hotelId, long? selected, CancellationToken ct)
    {
        if (hotelId is null)
            return [];

        currentUser.EnsureCanAccessHotel(hotelId.Value);
        return await db.RoomTypes.AsNoTracking()
            .Where(t => t.HotelId == hotelId && t.IsActive)
            .OrderBy(t => t.Name)
            .Select(t => new SelectListItem(t.Name, t.Id.ToString(), t.Id == selected))
            .ToListAsync(ct);
    }

    public async Task<List<SelectListItem>> RatePlansAsync(long hotelId, long? selected, CancellationToken ct)
    {
        currentUser.EnsureCanAccessHotel(hotelId);
        return await db.RatePlans.AsNoTracking()
            .Where(p => p.HotelId == hotelId && p.IsActive)
            .OrderBy(p => p.Code)
            .Select(p => new SelectListItem(p.Code + " - " + p.Name, p.Id.ToString(), p.Id == selected))
            .ToListAsync(ct);
    }
}
