using FluentValidation;
using HotelOps.Application.Common.Exceptions;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Models;
using HotelOps.Application.Common.Security;
using HotelOps.Application.Common.Validation;
using HotelOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelOps.Application.Features.Rates;

public interface IRatePlanService
{
    Task<PagedResult<RatePlanDto>> GetListAsync(RatePlanListQuery query, CancellationToken ct = default);
    Task<RatePlanDto> GetByIdAsync(long id, CancellationToken ct = default);
    Task<RatePlanDto> CreateAsync(RatePlanRequest request, CancellationToken ct = default);
    Task<RatePlanDto> UpdateAsync(long id, RatePlanRequest request, CancellationToken ct = default);
    Task DeactivateAsync(long id, CancellationToken ct = default);
    Task<IReadOnlyList<DailyPriceDto>> GetPricesAsync(long ratePlanId, long roomTypeId, DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<int> SetPricesAsync(long ratePlanId, SetPricesRequest request, CancellationToken ct = default);
}

public sealed class RatePlanService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IValidator<RatePlanRequest> planValidator,
    IValidator<SetPricesRequest> pricesValidator,
    ILogger<RatePlanService> logger) : IRatePlanService
{
    public async Task<PagedResult<RatePlanDto>> GetListAsync(RatePlanListQuery query, CancellationToken ct = default)
    {
        var hotelId = currentUser.ResolveHotelFilter(query.HotelId);
        var plans = db.RatePlans.AsNoTracking();
        if (hotelId is not null) plans = plans.Where(p => p.HotelId == hotelId);
        if (!query.IncludeInactive) plans = plans.Where(p => p.IsActive);
        if (!string.IsNullOrWhiteSpace(query.Search)) plans = plans.Where(p => p.Name.Contains(query.Search) || p.Code.Contains(query.Search));

        return await plans.OrderBy(p => p.HotelId).ThenBy(p => p.Name).Select(RatePlanDto.Projection).ToPagedResultAsync(query, ct);
    }

    public async Task<RatePlanDto> GetByIdAsync(long id, CancellationToken ct = default) =>
        await db.RatePlans.AsNoTracking().VisibleTo(currentUser).Where(p => p.Id == id).Select(RatePlanDto.Projection).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(RatePlan), id);

    public async Task<RatePlanDto> CreateAsync(RatePlanRequest request, CancellationToken ct = default)
    {
        await planValidator.ValidateAndThrowAppAsync(request, ct);
        currentUser.EnsureCanAccessHotel(request.HotelId);
        await EnsureCodeIsUniqueAsync(request.HotelId, request.Code, null, ct);

        var plan = new RatePlan { HotelId = request.HotelId };
        Apply(plan, request);
        db.RatePlans.Add(plan);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Rate plan {RatePlanCode} created in hotel {HotelId}", plan.Code, plan.HotelId);
        return await GetByIdAsync(plan.Id, ct);
    }

    public async Task<RatePlanDto> UpdateAsync(long id, RatePlanRequest request, CancellationToken ct = default)
    {
        await planValidator.ValidateAndThrowAppAsync(request, ct);
        var plan = await FindAsync(id, ct);
        if (plan.HotelId != request.HotelId)
            throw new BusinessRuleException("A rate plan cannot be moved to another hotel.");
        await EnsureCodeIsUniqueAsync(plan.HotelId, request.Code, id, ct);

        Apply(plan, request);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Rate plan {RatePlanId} updated by {UserId}", id, currentUser.UserId);
        return await GetByIdAsync(id, ct);
    }

    public async Task DeactivateAsync(long id, CancellationToken ct = default)
    {
        var plan = await FindAsync(id, ct);
        plan.IsActive = false;
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<DailyPriceDto>> GetPricesAsync(long ratePlanId, long roomTypeId, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        if (to < from || to.DayNumber - from.DayNumber >= SetPricesRequestValidator.MaxDays)
            throw new BusinessRuleException($"Date range must be valid and at most {SetPricesRequestValidator.MaxDays} days.");

        var plan = await FindAsync(ratePlanId, ct);
        var roomType = await db.RoomTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == roomTypeId && t.HotelId == plan.HotelId, ct)
                       ?? throw new NotFoundException(nameof(RoomType), roomTypeId);

        var overrides = await db.RatePlanPrices.AsNoTracking()
            .Where(p => p.RatePlanId == ratePlanId && p.RoomTypeId == roomTypeId && p.Date >= from && p.Date <= to)
            .ToDictionaryAsync(p => p.Date, p => p.Price, ct);

        var result = new List<DailyPriceDto>();
        for (var d = from; d <= to; d = d.AddDays(1))
            result.Add(overrides.TryGetValue(d, out var price) ? new(d, price, true) : new(d, roomType.BasePrice, false));
        return result;
    }

    /// <summary>
    /// Toplu fiyat güncelleme. Mevcut rezervasyonları ETKİLEMEZ: rezervasyonlar gecelik fiyatın
    /// o anki kopyasını (ReservationNight) saklar (Doküman Bölüm 10, UT-007).
    /// </summary>
    public async Task<int> SetPricesAsync(long ratePlanId, SetPricesRequest request, CancellationToken ct = default)
    {
        await pricesValidator.ValidateAndThrowAppAsync(request, ct);
        var plan = await FindAsync(ratePlanId, ct);
        if (!await db.RoomTypes.AnyAsync(t => t.Id == request.RoomTypeId && t.HotelId == plan.HotelId, ct))
            throw new BusinessRuleException("Room type does not belong to the rate plan's hotel.", "invalid-room-type");

        var days = request.DaysOfWeek is { Length: > 0 } ? request.DaysOfWeek.ToHashSet() : null;
        var dates = new List<DateOnly>();
        for (var d = request.From; d <= request.To; d = d.AddDays(1))
            if (days is null || days.Contains(d.DayOfWeek))
                dates.Add(d);

        var existing = await db.RatePlanPrices
            .Where(p => p.RatePlanId == ratePlanId && p.RoomTypeId == request.RoomTypeId && p.Date >= request.From && p.Date <= request.To)
            .ToDictionaryAsync(p => p.Date, ct);

        foreach (var date in dates)
        {
            if (existing.TryGetValue(date, out var price))
                price.Price = request.Price;
            else
                db.RatePlanPrices.Add(new RatePlanPrice { RatePlanId = ratePlanId, RoomTypeId = request.RoomTypeId, Date = date, Price = request.Price });
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Rate plan {RatePlanId}: {Count} daily price(s) set to {Price} for room type {RoomTypeId} by {UserId}",
            ratePlanId, dates.Count, request.Price, request.RoomTypeId, currentUser.UserId);
        return dates.Count;
    }

    private async Task<RatePlan> FindAsync(long id, CancellationToken ct) =>
        await db.RatePlans.VisibleTo(currentUser).FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException(nameof(RatePlan), id);

    private async Task EnsureCodeIsUniqueAsync(long hotelId, string code, long? excludeId, CancellationToken ct)
    {
        if (await db.RatePlans.AnyAsync(p => p.HotelId == hotelId && p.Code == code && p.Id != excludeId, ct))
            throw new ConflictException($"Rate plan code '{code}' already exists in this hotel.", "duplicate-rate-plan-code");
    }

    private static void Apply(RatePlan p, RatePlanRequest r)
    {
        p.Name = r.Name.Trim();
        p.Code = r.Code.Trim();
        p.Description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
        p.CancellationPolicy = string.IsNullOrWhiteSpace(r.CancellationPolicy) ? null : r.CancellationPolicy.Trim();
        p.IsRefundable = r.IsRefundable;
        p.FreeCancellationDays = r.FreeCancellationDays;
        p.LateCancellationFeePercent = r.LateCancellationFeePercent;
        p.RequiredDepositPercent = r.RequiredDepositPercent;
        p.MinimumStay = r.MinimumStay;
        p.MaximumStay = r.MaximumStay;
        p.IsActive = r.IsActive;
    }
}
