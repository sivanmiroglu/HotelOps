using System.ComponentModel.DataAnnotations;
using HotelOps.Application.Features.Hotels;

namespace HotelOps.Mvc.Models.Inventory;

/// <summary>
/// Otel formu. Kurallar FluentValidation'da (Application) olduğu için burada tekrar yazmıyoruz;
/// sadece etiketler ve input tipleri için DataAnnotations kullanıyoruz.
/// </summary>
public sealed class HotelFormModel
{
    public long? Id { get; set; }

    [Display(Name = "Otel adı")] public string Name { get; set; } = "";
    [Display(Name = "Kod")] public string Code { get; set; } = "";
    [Display(Name = "Adres")] public string Address { get; set; } = "";
    [Display(Name = "Telefon")] public string Phone { get; set; } = "";
    [Display(Name = "E-posta")] public string Email { get; set; } = "";
    [Display(Name = "Check-in saati")] public TimeOnly CheckInTime { get; set; } = new(14, 0);
    [Display(Name = "Check-out saati")] public TimeOnly CheckOutTime { get; set; } = new(12, 0);
    [Display(Name = "Para birimi")] public string CurrencyCode { get; set; } = "TRY";
    [Display(Name = "Vergi oranı (%)")] public decimal TaxRatePercent { get; set; } = 10;
    [Display(Name = "Saat dilimi")] public string TimeZoneId { get; set; } = "Europe/Istanbul";

    // Formda kullanıcı "10" yazar (yüzde); sistem 0.10 saklar.
    public HotelRequest ToRequest() => new(Name, Code?.ToUpperInvariant() ?? "", Address, Phone, Email,
        CheckInTime, CheckOutTime, CurrencyCode?.ToUpperInvariant() ?? "", TaxRatePercent / 100m, TimeZoneId);

    public static HotelFormModel From(HotelDto h) => new()
    {
        Id = h.Id, Name = h.Name, Code = h.Code, Address = h.Address, Phone = h.Phone, Email = h.Email,
        CheckInTime = h.CheckInTime, CheckOutTime = h.CheckOutTime, CurrencyCode = h.CurrencyCode,
        TaxRatePercent = h.TaxRate * 100m, TimeZoneId = h.TimeZoneId,
    };
}
