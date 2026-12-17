using System.Linq.Expressions;
using HotelOps.Application.Common.Models;
using HotelOps.Domain.Entities;
using HotelOps.Domain.Enums;

namespace HotelOps.Application.Features.Guests;

/// <summary>Misafir. Kimlik numarası her zaman MASKELİ döner (Doküman Bölüm 37).</summary>
public sealed record GuestDto(
    long Id,
    string FirstName,
    string LastName,
    string FullName,
    string? Email,
    string? Phone,
    IdentityType? IdentityType,
    string? IdentityNumberMasked,
    string? Nationality,
    DateOnly? BirthDate,
    string? Address,
    string? Notes,
    bool HasCompleteIdentity)
{
    public static readonly Expression<Func<Guest, GuestDto>> Projection = g => new GuestDto(
        g.Id, g.FirstName, g.LastName, g.FirstName + " " + g.LastName, g.Email, g.Phone, g.IdentityType,
        SensitiveData.Mask(g.IdentityNumber), g.Nationality, g.BirthDate, g.Address, g.Notes,
        g.IdentityType != null && g.IdentityNumber != null && g.IdentityNumber != "");
}

public sealed record GuestListQuery : PagedQuery;

/// <summary>
/// Oluşturma/güncelleme. Güncellemede IdentityNumber boş gönderilirse mevcut değer korunur:
/// istemci maskeli değeri hiç görmediği gerçek numarayla değiştirmek zorunda kalmaz.
/// </summary>
public sealed record GuestRequest(
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    IdentityType? IdentityType,
    string? IdentityNumber,
    string? Nationality,
    DateOnly? BirthDate,
    string? Address,
    string? Notes);

public static class SensitiveData
{
    /// <summary>"12345678901" -> "*******8901". 4 karakterden kısa değerler tamamen maskelenir.</summary>
    public static string? Mask(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return value;
        return value.Length <= 4 ? new string('*', value.Length) : new string('*', value.Length - 4) + value[^4..];
    }
}
