using System.Linq.Expressions;
using HotelOps.Application.Common.Models;
using HotelOps.Domain.Entities;

namespace HotelOps.Application.Features.Rates;

public sealed record RatePlanDto(
    long Id, long HotelId, string Name, string Code, string? Description, string? CancellationPolicy,
    bool IsRefundable, int FreeCancellationDays, decimal LateCancellationFeePercent, decimal RequiredDepositPercent,
    int MinimumStay, int? MaximumStay, bool IsActive)
{
    public static readonly Expression<Func<RatePlan, RatePlanDto>> Projection = p => new RatePlanDto(
        p.Id, p.HotelId, p.Name, p.Code, p.Description, p.CancellationPolicy, p.IsRefundable, p.FreeCancellationDays,
        p.LateCancellationFeePercent, p.RequiredDepositPercent, p.MinimumStay, p.MaximumStay, p.IsActive);
}

public sealed record RatePlanListQuery : PagedQuery
{
    public long? HotelId { get; init; }
    public bool IncludeInactive { get; init; }
}

public sealed record RatePlanRequest(
    long HotelId, string Name, string Code, string? Description, string? CancellationPolicy,
    bool IsRefundable, int FreeCancellationDays, decimal LateCancellationFeePercent, decimal RequiredDepositPercent,
    int MinimumStay, int? MaximumStay, bool IsActive = true);

/// <summary>Bir günün fiyatı. IsOverride=false ise o gün için özel fiyat yok, oda tipinin taban fiyatı kullanılır.</summary>
public sealed record DailyPriceDto(DateOnly Date, decimal Price, bool IsOverride);

/// <summary>
/// Toplu fiyat girişi: "Standard, 1-31 Ekim, hafta sonları 3500". DaysOfWeek boşsa tüm günler.
/// Var olan fiyatlar güncellenir, olmayanlar eklenir (upsert).
/// </summary>
public sealed record SetPricesRequest(long RoomTypeId, DateOnly From, DateOnly To, decimal Price, DayOfWeek[]? DaysOfWeek = null);
