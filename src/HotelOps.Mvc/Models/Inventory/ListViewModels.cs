using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.Hotels;
using HotelOps.Application.Features.Rooms;
using HotelOps.Application.Features.RoomTypes;
using HotelOps.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HotelOps.Mvc.Models.Inventory;

public sealed class HotelListViewModel
{
    public required PagedResult<HotelDto> Result { get; init; }
    public required PagedQuery Query { get; init; }
}

public sealed class RoomTypeListViewModel
{
    public required PagedResult<RoomTypeDto> Result { get; init; }
    public required RoomTypeListQuery Query { get; init; }
    public IEnumerable<SelectListItem> Hotels { get; init; } = [];
}

public sealed class RoomListViewModel
{
    public required PagedResult<RoomDto> Result { get; init; }
    public required RoomListQuery Query { get; init; }
    public IEnumerable<SelectListItem> Hotels { get; init; } = [];
    public IEnumerable<SelectListItem> RoomTypes { get; init; } = [];

    /// <summary>Her oda için kullanıcının elle seçebileceği yeni durumlar (butonlar).</summary>
    public required Func<RoomStatus, IReadOnlyList<RoomStatus>> AllowedTransitions { get; init; }
}
