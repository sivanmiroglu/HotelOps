using HotelOps.Application.Common.Exceptions;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Security;
using HotelOps.Domain.Entities;
using HotelOps.Domain.Pricing;
using Microsoft.EntityFrameworkCore;

namespace HotelOps.Application.Features.Pricing;

public sealed record PriceQuoteRequest(long RoomTypeId, long RatePlanId, DateOnly CheckIn, DateOnly CheckOut, decimal Discount = 0m);

public sealed record PriceQuoteDto(
    long RoomTypeId, long RatePlanId, DateOnly CheckIn, DateOnly CheckOut, int NightCount, string CurrencyCode,
    IReadOnlyList<NightPrice> Nights, decimal SubTotal, decimal DiscountTotal, decimal TaxTotal, decimal GrandTotal,
    decimal RequiredDeposit);

public interface IPricingService
{
    /// <summary>Gecelik fiyatları ve toplamı hesaplar. Müsaitlik ve rezervasyon bu metodu kullanır.</summary>
    Task<PriceQuoteDto> QuoteAsync(PriceQuoteRequest request, CancellationToken ct = default);
}

public sealed class PricingService(IApplicationDbContext db, ICurrentUser currentUser) : IPricingService
{
    public const int MaxNights = 60;

    public async Task<PriceQuoteDto> QuoteAsync(PriceQuoteRequest request, CancellationToken ct = default)
    {
        var nights = request.CheckOut.DayNumber - request.CheckIn.DayNumber;
        if (nights <= 0)
            throw new BusinessRuleException("Check-out date must be after check-in date.", "invalid-dates"); // BR-RES-001
        if (nights > MaxNights)
            throw new BusinessRuleException($"A stay cannot be longer than {MaxNights} nights.", "stay-too-long");

        var roomType = await db.RoomTypes.AsNoTracking().VisibleTo(currentUser).Include(t => t.Hotel)
                           .FirstOrDefaultAsync(t => t.Id == request.RoomTypeId, ct)
                       ?? throw new NotFoundException(nameof(RoomType), request.RoomTypeId);

        var plan = await db.RatePlans.AsNoTracking()
                       .FirstOrDefaultAsync(p => p.Id == request.RatePlanId && p.HotelId == roomType.HotelId && p.IsActive, ct)
                   ?? throw new NotFoundException(nameof(RatePlan), request.RatePlanId);

        if (!plan.IsStayLengthAllowed(nights))
            throw new BusinessRuleException(
                $"Rate plan '{plan.Code}' requires a stay of {plan.MinimumStay}" + (plan.MaximumStay is { } max ? $"-{max}" : "+") + " nights.",
                "stay-length");

        var overrides = await db.RatePlanPrices.AsNoTracking()
            .Where(p => p.RatePlanId == plan.Id && p.RoomTypeId == roomType.Id && p.Date >= request.CheckIn && p.Date < request.CheckOut)
            .ToDictionaryAsync(p => p.Date, p => p.Price, ct);

        // Her gece ayrı fiyatlanır (Doküman Bölüm 10): o gün için plan fiyatı yoksa oda tipinin taban fiyatı.
        var rates = PriceCalculator.StayDates(request.CheckIn, request.CheckOut)
            .Select(d => (d, overrides.TryGetValue(d, out var p) ? p : roomType.BasePrice))
            .ToList();

        var breakdown = PriceCalculator.Calculate(rates, request.Discount, roomType.Hotel.TaxRate);

        return new PriceQuoteDto(roomType.Id, plan.Id, request.CheckIn, request.CheckOut, breakdown.NightCount,
            roomType.Hotel.CurrencyCode, breakdown.Nights, breakdown.SubTotal, breakdown.DiscountTotal,
            breakdown.TaxTotal, breakdown.GrandTotal, plan.RequiredDeposit(breakdown.GrandTotal));
    }
}
