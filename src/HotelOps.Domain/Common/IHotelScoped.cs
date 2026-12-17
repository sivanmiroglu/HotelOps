namespace HotelOps.Domain.Common;

/// <summary>
/// Bir otele ait olan entity'ler. Kaynak bazlı yetkilendirmede (Doküman 36.2)
/// "bu kayıt kullanıcının otelinde mi?" kontrolünü tüm bu entity'lere tek bir yerden uygularız.
/// </summary>
public interface IHotelScoped
{
    long HotelId { get; }
}
