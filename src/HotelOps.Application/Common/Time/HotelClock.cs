using HotelOps.Application.Common.Exceptions;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HotelOps.Application.Common.Time;

/// <summary>
/// NFR-006: Sistem UTC saklar ama "bugün" otelin yerel saatine göredir.
/// İstanbul'da gece 01:00 iken UTC hâlâ dündür; "geçmiş tarihe rezervasyon" (BR-RES-002) ve
/// "bugünkü check-in'ler" gibi kurallar otelin takvimine göre çalışmalıdır.
/// </summary>
public interface IHotelClock
{
    Task<DateOnly> TodayAsync(long hotelId, CancellationToken ct = default);
    DateTime UtcNow { get; }
}

public sealed class HotelClock(IApplicationDbContext db, TimeProvider timeProvider) : IHotelClock
{
    public DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<DateOnly> TodayAsync(long hotelId, CancellationToken ct = default)
    {
        var timeZoneId = await db.Hotels.Where(h => h.Id == hotelId).Select(h => h.TimeZoneId).FirstOrDefaultAsync(ct)
                         ?? throw new NotFoundException(nameof(Hotel), hotelId);
        var local = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(timeZoneId));
        return DateOnly.FromDateTime(local.DateTime);
    }
}
