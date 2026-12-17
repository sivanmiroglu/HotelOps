using System.Linq.Expressions;
using HotelOps.Application.Common.Models;
using HotelOps.Domain.Entities;
using HotelOps.Domain.Enums;

namespace HotelOps.Application.Features.Rooms;

public sealed record RoomDto(
    long Id,
    long HotelId,
    long RoomTypeId,
    string RoomTypeName,
    string RoomNumber,
    string? Floor,
    RoomStatus Status,
    bool IsActive,
    string? Notes,
    /// <summary>Concurrency token (base64). Güncelleme isteğinde aynen geri gönderilmelidir.</summary>
    string RowVersion)
{
    public static readonly Expression<Func<Room, RoomDto>> Projection = r => new RoomDto(
        r.Id, r.HotelId, r.RoomTypeId, r.RoomType.Name, r.RoomNumber, r.Floor, r.Status, r.IsActive, r.Notes,
        Convert.ToBase64String(r.RowVersion));
}

public sealed record RoomListQuery : PagedQuery
{
    public long? HotelId { get; init; }
    public long? RoomTypeId { get; init; }
    public RoomStatus? Status { get; init; }
    public string? Floor { get; init; }
    public bool IncludeInactive { get; init; }
}

public sealed record CreateRoomRequest(long HotelId, long RoomTypeId, string RoomNumber, string? Floor, string? Notes);

public sealed record UpdateRoomRequest(
    long RoomTypeId,
    string RoomNumber,
    string? Floor,
    bool IsActive,
    string? Notes,
    string RowVersion);

/// <summary>
/// PATCH /rooms/{id}/status. RowVersion opsiyonel: verilirse "ben bu odayı en son şu haliyle gördüm"
/// demektir ve arada değişmişse 409 döner. Room Rack gibi hızlı ekranlarda verilmeyebilir; o durumda
/// sadece durum makinesi kuralları kontrol edilir.
/// </summary>
public sealed record ChangeRoomStatusRequest(RoomStatus Status, string? RowVersion = null);
