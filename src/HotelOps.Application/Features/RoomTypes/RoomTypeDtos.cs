using System.Linq.Expressions;
using HotelOps.Application.Common.Models;
using HotelOps.Domain.Entities;

namespace HotelOps.Application.Features.RoomTypes;

public sealed record RoomTypeDto(
    long Id,
    long HotelId,
    string HotelName,
    string Name,
    string Code,
    string? Description,
    int BaseCapacity,
    int MaxAdults,
    int MaxChildren,
    string? BedInfo,
    decimal BasePrice,
    bool IsActive,
    int RoomCount)
{
    public static readonly Expression<Func<RoomType, RoomTypeDto>> Projection = t => new RoomTypeDto(
        t.Id, t.HotelId, t.Hotel.Name, t.Name, t.Code, t.Description,
        t.BaseCapacity, t.MaxAdults, t.MaxChildren, t.BedInfo, t.BasePrice, t.IsActive,
        t.Rooms.Count(r => r.IsActive));
}

public sealed record RoomTypeListQuery : PagedQuery
{
    public long? HotelId { get; init; }
    public bool IncludeInactive { get; init; }
}

/// <summary>Oda tipi oluşturma. HotelId sadece oluştururken verilir; sonradan değiştirilemez.</summary>
public sealed record CreateRoomTypeRequest(
    long HotelId,
    string Name,
    string Code,
    string? Description,
    int BaseCapacity,
    int MaxAdults,
    int MaxChildren,
    string? BedInfo,
    decimal BasePrice) : IRoomTypeFields;

public sealed record UpdateRoomTypeRequest(
    string Name,
    string Code,
    string? Description,
    int BaseCapacity,
    int MaxAdults,
    int MaxChildren,
    string? BedInfo,
    decimal BasePrice,
    bool IsActive) : IRoomTypeFields;

/// <summary>Create ve Update isteklerinin ortak alanları: validation kurallarını bir kez yazmak için.</summary>
public interface IRoomTypeFields
{
    string Name { get; }
    string Code { get; }
    string? Description { get; }
    int BaseCapacity { get; }
    int MaxAdults { get; }
    int MaxChildren { get; }
    string? BedInfo { get; }
    decimal BasePrice { get; }
}
