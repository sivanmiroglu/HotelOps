using System.Linq.Expressions;
using HotelOps.Domain.Entities;

namespace HotelOps.Application.Features.Hotels;

public sealed record HotelDto(
    long Id,
    string Name,
    string Code,
    string Address,
    string Phone,
    string Email,
    TimeOnly CheckInTime,
    TimeOnly CheckOutTime,
    string CurrencyCode,
    decimal TaxRate,
    string TimeZoneId,
    bool IsActive)
{
    /// <summary>
    /// Entity -> DTO dönüşümü bir Expression olarak yazıldı; EF Core bunu SQL'e çevirir ve
    /// sadece gereken kolonları SELECT eder (Doküman Bölüm 41: projection SQL tarafında).
    /// AutoMapper kullanmıyoruz: ticari lisansa geçti ve elle mapping derleme zamanında kontrol edilir.
    /// </summary>
    public static readonly Expression<Func<Hotel, HotelDto>> Projection = h => new HotelDto(
        h.Id, h.Name, h.Code, h.Address, h.Phone, h.Email,
        h.CheckInTime, h.CheckOutTime, h.CurrencyCode, h.TaxRate, h.TimeZoneId, h.IsActive);
}

/// <summary>Otel oluşturma ve güncelleme isteği (aynı alanlar).</summary>
public sealed record HotelRequest(
    string Name,
    string Code,
    string Address,
    string Phone,
    string Email,
    TimeOnly CheckInTime,
    TimeOnly CheckOutTime,
    string CurrencyCode,
    decimal TaxRate,
    string TimeZoneId);
