using HotelOps.Application.Common.Interfaces;
using HotelOps.Domain.Entities;
using HotelOps.Domain.Enums;
using HotelOps.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HotelOps.Application.Features.Reservations;

/// <summary>
/// Müsaitlik hesabı (Doküman Bölüm 12):
///   Müsait(tip, gece) = Satılabilir oda sayısı(tip) − O geceyi kapsayan aktif rezervasyon sayısı(tip)
///   Müsait(tip, konaklama) = konaklamadaki gecelerin MİNİMUMU
/// "Aktif" = Pending, Confirmed, CheckedIn. İptal / No-show / çıkış yapmış rezervasyonlar envanteri bırakır.
/// </summary>
internal static class Inventory
{
    public static async Task<Dictionary<long, (int Total, int Available)>> GetAsync(
        IApplicationDbContext db, long hotelId, DateOnly checkIn, DateOnly checkOut,
        IReadOnlyCollection<long>? roomTypeIds = null, long? excludeReservationId = null, CancellationToken ct = default)
    {
        var rooms = db.Rooms.AsNoTracking().Where(r => r.HotelId == hotelId && r.IsActive
            && r.Status != RoomStatus.OutOfService && r.Status != RoomStatus.Maintenance);
        if (roomTypeIds is not null)
            rooms = rooms.Where(r => roomTypeIds.Contains(r.RoomTypeId));
        var totals = await rooms.GroupBy(r => r.RoomTypeId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var reservations = db.Reservations.AsNoTracking().Where(r => r.HotelId == hotelId
            && ReservationStatusTransitions.Blocking.Contains(r.Status)
            && r.CheckInDate < checkOut && checkIn < r.CheckOutDate);
        if (excludeReservationId is not null)
            reservations = reservations.Where(r => r.Id != excludeReservationId);
        if (roomTypeIds is not null)
            reservations = reservations.Where(r => roomTypeIds.Contains(r.RoomTypeId));
        var booked = await reservations.Select(r => new { r.RoomTypeId, r.CheckInDate, r.CheckOutDate }).ToListAsync(ct);

        var result = new Dictionary<long, (int, int)>();
        foreach (var typeId in totals.Keys.Union(roomTypeIds ?? []).Distinct())
        {
            var total = totals.GetValueOrDefault(typeId);
            var maxBooked = 0;
            for (var d = checkIn; d < checkOut; d = d.AddDays(1))
            {
                var day = d;
                maxBooked = Math.Max(maxBooked, booked.Count(b => b.RoomTypeId == typeId && b.CheckInDate <= day && day < b.CheckOutDate));
            }
            result[typeId] = (total, Math.Max(0, total - maxBooked));
        }
        return result;
    }

    /// <summary>Oda bu tarihlerde başka bir aktif rezervasyona atanmış mı?</summary>
    public static Task<bool> IsRoomTakenAsync(IApplicationDbContext db, long roomId, DateOnly checkIn, DateOnly checkOut,
        long? excludeReservationId, CancellationToken ct) =>
        db.Reservations.AnyAsync(r => r.RoomId == roomId && r.Id != excludeReservationId
            && ReservationStatusTransitions.Blocking.Contains(r.Status)
            && r.CheckInDate < checkOut && checkIn < r.CheckOutDate, ct);
}
