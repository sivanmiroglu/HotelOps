using HotelOps.Application.Common.Exceptions;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Domain.Common;

namespace HotelOps.Application.Common.Security;

/// <summary>
/// Kaynak bazlı yetkilendirme yardımcıları (Doküman 36.2).
/// Rol kontrolü tek başına yetmez: Receptionist rolü "rezervasyon oluşturabilir" der ama
/// "HANGİ otelde?" sorusunu cevaplamaz. Bu sınıf o soruyu cevaplar.
/// Kural: Admin tüm otelleri görür; diğer herkes yalnızca kendi HotelId'sini.
/// </summary>
public static class CurrentUserExtensions
{
    public static bool IsAdmin(this ICurrentUser user) => user.IsInRole(Roles.Admin);

    public static bool IsInAnyRole(this ICurrentUser user, params string[] roles) => roles.Any(user.IsInRole);

    /// <summary>
    /// Liste sorgularında hangi otelin verisinin döneceğini belirler.
    ///  - Admin: istediği oteli (null = tüm oteller).
    ///  - Diğerleri: her zaman kendi oteli. Başka bir otel isterse 403.
    /// </summary>
    public static long? ResolveHotelFilter(this ICurrentUser user, long? requestedHotelId)
    {
        if (user.IsAdmin())
            return requestedHotelId;

        var ownHotelId = user.HotelId ?? throw new ForbiddenException("User is not assigned to a hotel.");
        if (requestedHotelId is not null && requestedHotelId != ownHotelId)
            throw new ForbiddenException("You can only access data of your own hotel.");

        return ownHotelId;
    }

    /// <summary>Yeni kayıt oluştururken: kullanıcı bu otel adına işlem yapabilir mi? Değilse 403.</summary>
    public static void EnsureCanAccessHotel(this ICurrentUser user, long hotelId)
    {
        if (!user.CanAccessHotel(hotelId))
            throw new ForbiddenException("You can only access data of your own hotel.");
    }

    public static bool CanAccessHotel(this ICurrentUser user, long hotelId) =>
        user.IsAdmin() || user.HotelId == hotelId;

    /// <summary>
    /// Sorguyu kullanıcının görebileceği otellerle sınırlar. Id ile kayıt getirirken kullanılır:
    /// başka otelin kaydı "yok" gibi görünür (404). Böylece başka otelde böyle bir kaydın
    /// var olup olmadığı bile dışarı sızmaz.
    /// </summary>
    public static IQueryable<T> VisibleTo<T>(this IQueryable<T> query, ICurrentUser user) where T : IHotelScoped
    {
        if (user.IsAdmin())
            return query;

        var hotelId = user.HotelId ?? -1;
        return query.Where(x => x.HotelId == hotelId);
    }
}
