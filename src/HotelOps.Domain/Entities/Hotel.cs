using HotelOps.Domain.Common;

namespace HotelOps.Domain.Entities;

/// <summary>
/// Otel (Doküman 13.2). Sistem çoklu oteli destekler; kullanıcılar bir otele bağlıdır.
/// </summary>
public class Hotel : AuditableEntity
{
    public string Name { get; set; } = null!;

    /// <summary>Benzersiz otel kodu, örn: IST01.</summary>
    public string Code { get; set; } = null!;

    public string Address { get; set; } = null!;
    public string Phone { get; set; } = null!;
    public string Email { get; set; } = null!;

    public TimeOnly CheckInTime { get; set; }
    public TimeOnly CheckOutTime { get; set; }

    /// <summary>ISO 4217 para birimi: TRY, EUR, USD.</summary>
    public string CurrencyCode { get; set; } = "TRY";

    /// <summary>Varsayılan vergi oranı. 0.10 = %10.</summary>
    public decimal TaxRate { get; set; }

    /// <summary>
    /// IANA saat dilimi, örn: Europe/Istanbul.
    /// NFR-006: Tarih-saatler UTC saklanır, kullanıcıya otelin yerel saatiyle gösterilir.
    /// </summary>
    public string TimeZoneId { get; set; } = "Europe/Istanbul";

    public bool IsActive { get; set; } = true;
}
