using HotelOps.Domain.Common;
using HotelOps.Domain.Enums;

namespace HotelOps.Domain.Entities;

/// <summary>
/// Misafir profili (Doküman 13.5, FR-006). Otele değil zincire aittir: aynı misafir
/// İstanbul'da da Antalya'da da konaklayabilir. Fiziksel silinmez (soft delete).
/// </summary>
public class Guest : AuditableEntity, ISoftDeletable
{
    public string FirstName { get; set; } = null!;
    public string LastName { get; set; } = null!;
    public string? Email { get; set; }
    public string? Phone { get; set; }

    public IdentityType? IdentityType { get; set; }

    /// <summary>Hassas veri (KVKK). API ve ekranlarda maskelenerek gösterilir.</summary>
    public string? IdentityNumber { get; set; }

    public string? Nationality { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? Address { get; set; }
    public string? Notes { get; set; }

    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public string FullName => $"{FirstName} {LastName}";

    /// <summary>Check-in için kimlik bilgisi zorunludur (FR-011: "misafir bilgileri tamamlanmış olmalıdır").</summary>
    public bool HasCompleteIdentity => IdentityType is not null && !string.IsNullOrWhiteSpace(IdentityNumber);
}
