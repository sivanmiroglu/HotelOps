using HotelOps.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace HotelOps.Infrastructure.Identity;

/// <summary>
/// Sistem kullanıcısı (Doküman 13.1). IdentityUser'dan türediği için Email, PasswordHash, LockoutEnd gibi
/// alanlar hazır gelir. Domain'de değil Infrastructure'da duruyor çünkü IdentityUser bir framework sınıfı;
/// Domain katmanını framework bağımlılığından temiz tutmak istiyoruz.
/// </summary>
public class ApplicationUser : IdentityUser
{
    public string FirstName { get; set; } = null!;
    public string LastName { get; set; } = null!;

    /// <summary>Kullanıcının bağlı olduğu otel. Admin için null = tüm oteller.</summary>
    public long? HotelId { get; set; }
    public Hotel? Hotel { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }

    public string FullName => $"{FirstName} {LastName}";
}
