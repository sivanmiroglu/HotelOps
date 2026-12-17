using System.ComponentModel.DataAnnotations;
using HotelOps.Application.Features.Rooms;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HotelOps.Mvc.Models.Inventory;

public sealed class RoomFormModel
{
    public long? Id { get; set; }

    [Display(Name = "Otel")] public long HotelId { get; set; }
    [Display(Name = "Oda tipi")] public long RoomTypeId { get; set; }
    [Display(Name = "Oda numarası")] public string RoomNumber { get; set; } = "";
    [Display(Name = "Kat")] public string? Floor { get; set; }
    [Display(Name = "Aktif")] public bool IsActive { get; set; } = true;
    [Display(Name = "Not")] public string? Notes { get; set; }

    /// <summary>Concurrency token. Formda gizli alan olarak taşınır (Doküman Bölüm 43).</summary>
    public string? RowVersion { get; set; }

    public IEnumerable<SelectListItem> Hotels { get; set; } = [];
    public IEnumerable<SelectListItem> RoomTypes { get; set; } = [];

    public CreateRoomRequest ToCreateRequest() => new(HotelId, RoomTypeId, RoomNumber, Floor, Notes);

    public UpdateRoomRequest ToUpdateRequest() => new(RoomTypeId, RoomNumber, Floor, IsActive, Notes, RowVersion ?? "");

    public static RoomFormModel From(RoomDto r) => new()
    {
        Id = r.Id, HotelId = r.HotelId, RoomTypeId = r.RoomTypeId, RoomNumber = r.RoomNumber,
        Floor = r.Floor, IsActive = r.IsActive, Notes = r.Notes, RowVersion = r.RowVersion,
    };
}
