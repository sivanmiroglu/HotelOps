using HotelOps.Application.Common.Exceptions;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Security;
using HotelOps.Application.Common.Time;
using HotelOps.Domain.Entities;
using HotelOps.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelOps.Application.Features.Reports;

public sealed record DashboardDto(long HotelId, string HotelName, string CurrencyCode, DateOnly Today,
    int TotalRooms, int SellableRooms, int OccupiedRooms, decimal OccupancyPercent,
    int ArrivalsToday, int DeparturesToday, int InHouse,
    IReadOnlyDictionary<RoomStatus, int> RoomStatusCounts,
    int OpenHousekeepingTasks, int OpenMaintenanceTickets, decimal PaymentsToday, ReportDto Last30Days);

public sealed record DailyKpiDto(DateOnly Date, int SoldRooms, int AvailableRooms, decimal OccupancyPercent, decimal RoomRevenue);

public sealed record ReportDto(DateOnly From, DateOnly To, int AvailableRoomNights, int SoldRoomNights, decimal OccupancyPercent,
    decimal RoomRevenue, decimal Adr, decimal RevPar, int Reservations, int Cancelled, int NoShows, decimal CancellationRatePercent,
    decimal NoShowRatePercent, IReadOnlyList<DailyKpiDto> Daily);

public sealed record ReportQuery(long? HotelId, DateOnly From, DateOnly To);

public interface IReportService
{
    Task<DashboardDto> GetDashboardAsync(long? hotelId, CancellationToken ct = default);
    Task<ReportDto> GetReportAsync(ReportQuery query, CancellationToken ct = default);
}

/// <summary>
/// KPI tanımları (Doküman Bölüm 19):
///   Doluluk % = Satılan oda-gece / Satılabilir oda-gece × 100
///   ADR       = Oda geliri / Satılan oda-gece         (Average Daily Rate)
///   RevPAR    = Oda geliri / Satılabilir oda-gece     (Revenue Per Available Room)  = ADR × Doluluk
///   Oda geliri: vergisiz, indirim düşülmüş gecelik tutar (ReservationNights snapshot'ından).
///   Satılmış sayılanlar: Confirmed, CheckedIn, CheckedOut. İptal/No-show oranı: giriş tarihi aralıktaki rezervasyonlara göre.
/// </summary>
public sealed class ReportService(IApplicationDbContext db, ICurrentUser currentUser, IHotelClock clock) : IReportService
{
    private static readonly ReservationStatus[] Sold = [ReservationStatus.Confirmed, ReservationStatus.CheckedIn, ReservationStatus.CheckedOut];

    public async Task<DashboardDto> GetDashboardAsync(long? hotelId, CancellationToken ct = default)
    {
        var id = currentUser.ResolveHotelFilter(hotelId) ?? throw new BusinessRuleException("HotelId is required.", "hotel-required");
        var hotel = await db.Hotels.AsNoTracking().FirstOrDefaultAsync(h => h.Id == id, ct) ?? throw new NotFoundException(nameof(Hotel), id);
        var today = await clock.TodayAsync(id, ct);

        var statusCounts = await db.Rooms.AsNoTracking().Where(r => r.HotelId == id && r.IsActive)
            .GroupBy(r => r.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var total = statusCounts.Values.Sum();
        var sellable = total - statusCounts.GetValueOrDefault(RoomStatus.OutOfService) - statusCounts.GetValueOrDefault(RoomStatus.Maintenance);
        var occupied = statusCounts.GetValueOrDefault(RoomStatus.Occupied);

        var reservations = db.Reservations.AsNoTracking().Where(r => r.HotelId == id);
        var arrivals = await reservations.CountAsync(r => r.CheckInDate == today && (r.Status == ReservationStatus.Confirmed || r.Status == ReservationStatus.Pending), ct);
        var departures = await reservations.CountAsync(r => r.CheckOutDate == today && r.Status == ReservationStatus.CheckedIn, ct);
        var inHouse = await reservations.CountAsync(r => r.Status == ReservationStatus.CheckedIn, ct);

        var openTasks = await db.HousekeepingTasks.CountAsync(t => t.HotelId == id && t.Status != HousekeepingStatus.Completed && t.Status != HousekeepingStatus.Cancelled, ct);
        var openTickets = await db.MaintenanceTickets.CountAsync(t => t.HotelId == id && (t.Status == MaintenanceStatus.Open || t.Status == MaintenanceStatus.InProgress), ct);

        var dayStart = clock.UtcNow.Date;
        var payments = await db.Payments.Where(p => p.HotelId == id && p.Status != PaymentStatus.Failed && p.Status != PaymentStatus.Pending && p.CreatedAt >= dayStart)
            .Select(p => new { p.Type, p.Amount }).ToListAsync(ct);
        var paymentsToday = payments.Sum(p => p.Type == PaymentType.Refund ? -p.Amount : p.Amount);

        var last30 = await BuildReportAsync(id, today.AddDays(-29), today, ct);
        return new DashboardDto(id, hotel.Name, hotel.CurrencyCode, today, total, sellable, occupied, Percent(occupied, sellable),
            arrivals, departures, inHouse, statusCounts, openTasks, openTickets, paymentsToday, last30);
    }

    public async Task<ReportDto> GetReportAsync(ReportQuery query, CancellationToken ct = default)
    {
        if (query.To < query.From)
            throw new BusinessRuleException("'To' must be on or after 'From'.", "invalid-dates");
        if (query.To.DayNumber - query.From.DayNumber > 366)
            throw new BusinessRuleException("Report range cannot exceed 366 days.", "range-too-long");
        var id = currentUser.ResolveHotelFilter(query.HotelId) ?? throw new BusinessRuleException("HotelId is required.", "hotel-required");
        return await BuildReportAsync(id, query.From, query.To, ct);
    }

    private async Task<ReportDto> BuildReportAsync(long hotelId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        // Satılabilir oda: aktif ve satıştan çıkarılmamış odalar (anlık envanter — tarihçe tutulmadığı için basitleştirme).
        var sellableRooms = await db.Rooms.CountAsync(r => r.HotelId == hotelId && r.IsActive
            && r.Status != RoomStatus.OutOfService && r.Status != RoomStatus.Maintenance, ct);

        var nights = await db.Reservations.AsNoTracking()
            .Where(r => r.HotelId == hotelId && Sold.Contains(r.Status))
            .SelectMany(r => r.Nights)
            .Where(n => n.StayDate >= from && n.StayDate <= to)
            .GroupBy(n => n.StayDate)
            .Select(g => new { Date = g.Key, Sold = g.Count(), Revenue = g.Sum(n => n.BaseRate - n.DiscountAmount) })
            .ToDictionaryAsync(x => x.Date, ct);

        var daily = new List<DailyKpiDto>();
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            var x = nights.GetValueOrDefault(d);
            var sold = x?.Sold ?? 0;
            daily.Add(new DailyKpiDto(d, sold, sellableRooms, Percent(sold, sellableRooms), x?.Revenue ?? 0m));
        }

        var available = sellableRooms * daily.Count;
        var soldTotal = daily.Sum(d => d.SoldRooms);
        var revenue = daily.Sum(d => d.RoomRevenue);

        var statuses = await db.Reservations.AsNoTracking()
            .Where(r => r.HotelId == hotelId && r.CheckInDate >= from && r.CheckInDate <= to)
            .GroupBy(r => r.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var count = statuses.Values.Sum();
        var cancelled = statuses.GetValueOrDefault(ReservationStatus.Cancelled);
        var noShows = statuses.GetValueOrDefault(ReservationStatus.NoShow);

        return new ReportDto(from, to, available, soldTotal, Percent(soldTotal, available), revenue,
            soldTotal == 0 ? 0 : Math.Round(revenue / soldTotal, 2), available == 0 ? 0 : Math.Round(revenue / available, 2),
            count, cancelled, noShows, Percent(cancelled, count), Percent(noShows, count), daily);
    }

    private static decimal Percent(int part, int whole) => whole == 0 ? 0 : Math.Round(part * 100m / whole, 1);
}
