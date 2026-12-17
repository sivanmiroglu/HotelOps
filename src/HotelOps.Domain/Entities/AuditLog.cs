namespace HotelOps.Domain.Entities;

/// <summary>
/// Kritik işlemlerin kaydı (Doküman Bölüm 20): kim, ne zaman, hangi kayıtta, neyi değiştirdi.
/// Sadece eklenir, asla güncellenmez/silinmez.
/// </summary>
public class AuditLog
{
    public long Id { get; set; }
    public long? HotelId { get; set; }
    public string? UserId { get; set; }
    public string? UserEmail { get; set; }
    public string Action { get; set; } = null!;
    public string EntityName { get; set; } = null!;
    public string EntityId { get; set; } = null!;
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public DateTime CreatedAt { get; set; }
}
