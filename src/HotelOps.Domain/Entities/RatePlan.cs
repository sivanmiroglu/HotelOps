using HotelOps.Domain.Common;

namespace HotelOps.Domain.Entities;

/// <summary>
/// Fiyat planı (Doküman 13.9, FR-013): Room Only, Bed &amp; Breakfast, Non-Refundable, Flexible...
/// Fiyatın kendisi RatePlanPrice'ta (gün + oda tipi bazında), plan ise kuralları taşır.
/// </summary>
public class RatePlan : AuditableEntity, IHotelScoped
{
    public long HotelId { get; set; }
    public Hotel Hotel { get; set; } = null!;

    public string Name { get; set; } = null!;
    public string Code { get; set; } = null!;
    public string? Description { get; set; }

    /// <summary>Misafire gösterilen iptal politikası metni.</summary>
    public string? CancellationPolicy { get; set; }

    public bool IsRefundable { get; set; } = true;

    /// <summary>Girişten en az bu kadar gün önce yapılan iptal ücretsizdir.</summary>
    public int FreeCancellationDays { get; set; }

    /// <summary>Geç iptalde alınacak ücret, toplamın oranı (0.50 = %50).</summary>
    public decimal LateCancellationFeePercent { get; set; }

    /// <summary>Check-in öncesi ödenmesi gereken minimum kapora oranı (BR-CI-004). 0 = kapora yok.</summary>
    public decimal RequiredDepositPercent { get; set; }

    public int MinimumStay { get; set; } = 1;
    public int? MaximumStay { get; set; }
    public bool IsActive { get; set; } = true;

    public bool IsStayLengthAllowed(int nights) =>
        nights >= MinimumStay && (MaximumStay is null || nights <= MaximumStay);

    /// <summary>
    /// FR-009: İptal bedeli.
    ///  - İade edilemez plan: toplamın tamamı.
    ///  - Girişe FreeCancellationDays veya daha fazla gün varken: ücretsiz.
    ///  - Daha geç: toplam × LateCancellationFeePercent.
    /// </summary>
    public decimal CalculateCancellationFee(decimal grandTotal, int daysBeforeArrival)
    {
        if (!IsRefundable)
            return grandTotal;
        if (daysBeforeArrival >= FreeCancellationDays)
            return 0m;
        return Math.Round(grandTotal * LateCancellationFeePercent, 2, MidpointRounding.AwayFromZero);
    }

    public decimal RequiredDeposit(decimal grandTotal) =>
        Math.Round(grandTotal * RequiredDepositPercent, 2, MidpointRounding.AwayFromZero);
}
