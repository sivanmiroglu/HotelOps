using System.ComponentModel.DataAnnotations;

namespace HotelOps.Infrastructure.Authentication;

/// <summary>
/// appsettings.json içindeki "Jwt" bölümü. SigningKey ASLA production config'ine yazılmaz;
/// environment variable (Jwt__SigningKey) veya secret store ile verilir (Doküman Bölüm 37).
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required] public string Issuer { get; init; } = null!;
    [Required] public string Audience { get; init; } = null!;

    /// <summary>HMAC-SHA256 için en az 32 karakter (256 bit).</summary>
    [Required, MinLength(32)] public string SigningKey { get; init; } = null!;

    [Range(1, 1440)] public int AccessTokenMinutes { get; init; } = 60;
}
