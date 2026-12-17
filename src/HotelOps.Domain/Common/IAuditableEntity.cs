namespace HotelOps.Domain.Common;

/// <summary>
/// Oluşturma / güncelleme zamanı ve kullanıcısı tutulan entity'ler.
/// Bu alanları elle doldurmayız; Infrastructure'daki AuditableEntityInterceptor
/// SaveChanges sırasında otomatik doldurur.
/// </summary>
public interface IAuditableEntity
{
    DateTime CreatedAt { get; set; }
    string? CreatedByUserId { get; set; }
    DateTime? UpdatedAt { get; set; }
    string? UpdatedByUserId { get; set; }
}
