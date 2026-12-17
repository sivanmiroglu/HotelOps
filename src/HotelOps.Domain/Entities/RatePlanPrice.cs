using HotelOps.Domain.Common;

namespace HotelOps.Domain.Entities;

/// <summary>
/// Tarih bazlı fiyat (Doküman 13.10, FR-014): "Standard oda, BAR planı, 10 Ekim = 3000 TL".
/// Bir gün için kayıt yoksa oda tipinin BasePrice'ı kullanılır.
/// </summary>
public class RatePlanPrice : BaseEntity
{
    public long RatePlanId { get; set; }
    public RatePlan RatePlan { get; set; } = null!;

    public long RoomTypeId { get; set; }
    public RoomType RoomType { get; set; } = null!;

    public DateOnly Date { get; set; }
    public decimal Price { get; set; }

    /// <summary>Doküman Bölüm 43: RatePlanPrice concurrency token.</summary>
    public byte[] RowVersion { get; set; } = [];
}
