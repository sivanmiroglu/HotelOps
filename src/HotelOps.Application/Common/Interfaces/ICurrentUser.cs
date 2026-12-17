namespace HotelOps.Application.Common.Interfaces;

/// <summary>
/// İsteği yapan kullanıcı. API'de JWT'den, MVC'de cookie'den okunur;
/// servisler hangisi olduğunu bilmez.
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    string? UserId { get; }
    string? Email { get; }

    /// <summary>Kullanıcının bağlı olduğu otel. Admin için null olabilir (tüm oteller).</summary>
    long? HotelId { get; }

    IReadOnlyCollection<string> Roles { get; }
    bool IsInRole(string role);
}
