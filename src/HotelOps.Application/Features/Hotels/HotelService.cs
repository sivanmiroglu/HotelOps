using HotelOps.Application.Common.Exceptions;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Models;
using FluentValidation;
using HotelOps.Application.Common.Security;
using HotelOps.Application.Common.Validation;
using HotelOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelOps.Application.Features.Hotels;

public interface IHotelService
{
    Task<PagedResult<HotelDto>> GetListAsync(PagedQuery query, CancellationToken ct = default);
    Task<HotelDto> GetByIdAsync(long id, CancellationToken ct = default);
    Task<HotelDto> CreateAsync(HotelRequest request, CancellationToken ct = default);
    Task<HotelDto> UpdateAsync(long id, HotelRequest request, CancellationToken ct = default);
    Task DeactivateAsync(long id, CancellationToken ct = default);
}

public sealed class HotelService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IValidator<HotelRequest> validator,
    ILogger<HotelService> logger) : IHotelService
{
    public async Task<PagedResult<HotelDto>> GetListAsync(PagedQuery query, CancellationToken ct = default)
    {
        var hotels = db.Hotels.AsNoTracking();

        // Admin olmayan kullanıcı sadece kendi otelini görür.
        if (!currentUser.IsAdmin())
        {
            var ownHotelId = currentUser.HotelId ?? -1;
            hotels = hotels.Where(h => h.Id == ownHotelId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
            hotels = hotels.Where(h => h.Name.Contains(query.Search) || h.Code.Contains(query.Search));

        hotels = (query.SortBy?.ToLowerInvariant(), query.IsDescending) switch
        {
            ("code", false) => hotels.OrderBy(h => h.Code),
            ("code", true) => hotels.OrderByDescending(h => h.Code),
            ("name", true) => hotels.OrderByDescending(h => h.Name),
            _ => hotels.OrderBy(h => h.Name),
        };

        return await hotels.Select(HotelDto.Projection).ToPagedResultAsync(query, ct);
    }

    public async Task<HotelDto> GetByIdAsync(long id, CancellationToken ct = default)
    {
        if (!currentUser.IsAdmin() && currentUser.HotelId != id)
            throw new NotFoundException(nameof(Hotel), id);

        return await db.Hotels.AsNoTracking()
                   .Where(h => h.Id == id)
                   .Select(HotelDto.Projection)
                   .FirstOrDefaultAsync(ct)
               ?? throw new NotFoundException(nameof(Hotel), id);
    }

    public async Task<HotelDto> CreateAsync(HotelRequest request, CancellationToken ct = default)
    {
        await validator.ValidateAndThrowAppAsync(request, ct);
        await EnsureCodeIsUniqueAsync(request.Code, excludeId: null, ct);

        var hotel = new Hotel();
        Apply(hotel, request);
        db.Hotels.Add(hotel);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Hotel {HotelCode} created with id {HotelId}", hotel.Code, hotel.Id);
        return await GetByIdAsync(hotel.Id, ct);
    }

    public async Task<HotelDto> UpdateAsync(long id, HotelRequest request, CancellationToken ct = default)
    {
        await validator.ValidateAndThrowAppAsync(request, ct);
        var hotel = await db.Hotels.FirstOrDefaultAsync(h => h.Id == id, ct)
                    ?? throw new NotFoundException(nameof(Hotel), id);

        await EnsureCodeIsUniqueAsync(request.Code, excludeId: id, ct);
        Apply(hotel, request);
        await db.SaveChangesAsync(ct);

        return await GetByIdAsync(id, ct);
    }

    /// <summary>Doküman Bölüm 21: DELETE oteli silmez, pasif hale getirir. Geçmiş rezervasyonlar korunur.</summary>
    public async Task DeactivateAsync(long id, CancellationToken ct = default)
    {
        var hotel = await db.Hotels.FirstOrDefaultAsync(h => h.Id == id, ct)
                    ?? throw new NotFoundException(nameof(Hotel), id);

        hotel.IsActive = false;
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Hotel {HotelCode} deactivated", hotel.Code);
    }

    /// <summary>
    /// Doküman Bölüm 16: Hotel.Code unique. Veritabanında unique index de var; burada önceden kontrol
    /// ederek kullanıcıya anlaşılır bir 409 mesajı veriyoruz. Aynı anda iki istek gelirse
    /// index yine de ikinciyi engeller (son savunma hattı).
    /// </summary>
    private async Task EnsureCodeIsUniqueAsync(string code, long? excludeId, CancellationToken ct)
    {
        if (await db.Hotels.AnyAsync(h => h.Code == code && h.Id != excludeId, ct))
            throw new ConflictException($"A hotel with code '{code}' already exists.", "duplicate-hotel-code");
    }

    private static void Apply(Hotel hotel, HotelRequest r)
    {
        hotel.Name = r.Name.Trim();
        hotel.Code = r.Code.Trim();
        hotel.Address = r.Address.Trim();
        hotel.Phone = r.Phone.Trim();
        hotel.Email = r.Email.Trim();
        hotel.CheckInTime = r.CheckInTime;
        hotel.CheckOutTime = r.CheckOutTime;
        hotel.CurrencyCode = r.CurrencyCode;
        hotel.TaxRate = r.TaxRate;
        hotel.TimeZoneId = r.TimeZoneId;
    }
}
