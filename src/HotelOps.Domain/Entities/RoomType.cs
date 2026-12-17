using HotelOps.Domain.Common;

namespace HotelOps.Domain.Entities;

/// <summary>Oda tipi: Standard, Deluxe, Suite... (Doküman 13.3, FR-004).</summary>
public class RoomType : AuditableEntity, IHotelScoped
{
    public long HotelId { get; set; }
    public Hotel Hotel { get; set; } = null!;

    public string Name { get; set; } = null!;

    /// <summary>Otel içinde benzersiz kısa kod, örn: STD, DLX.</summary>
    public string Code { get; set; } = null!;

    public string? Description { get; set; }

    /// <summary>Standart (fiyata dahil) kişi sayısı.</summary>
    public int BaseCapacity { get; set; }

    public int MaxAdults { get; set; }
    public int MaxChildren { get; set; }

    /// <summary>Yatak bilgisi, örn: "1 Double" veya "2 Single".</summary>
    public string? BedInfo { get; set; }

    /// <summary>Varsayılan taban gecelik fiyat. Tarih bazlı fiyatlar Sprint 4'te RatePlanPrice ile gelir.</summary>
    public decimal BasePrice { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<Room> Rooms { get; set; } = [];

    /// <summary>BR-RES-003: Kişi sayısı oda tipinin kapasitesini aşmamalıdır.</summary>
    public bool CanAccommodate(int adults, int children) =>
        adults >= 1 && adults <= MaxAdults && children >= 0 && children <= MaxChildren;
}
