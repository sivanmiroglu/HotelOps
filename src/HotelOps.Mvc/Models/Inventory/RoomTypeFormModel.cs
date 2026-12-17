using System.ComponentModel.DataAnnotations;
using HotelOps.Application.Features.RoomTypes;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HotelOps.Mvc.Models.Inventory;

public sealed class RoomTypeFormModel
{
    public long? Id { get; set; }

    [Display(Name = "Otel")] public long HotelId { get; set; }
    [Display(Name = "Ad")] public string Name { get; set; } = "";
    [Display(Name = "Kod")] public string Code { get; set; } = "";
    [Display(Name = "Açıklama")] public string? Description { get; set; }
    [Display(Name = "Standart kapasite")] public int BaseCapacity { get; set; } = 2;
    [Display(Name = "Maks. yetişkin")] public int MaxAdults { get; set; } = 2;
    [Display(Name = "Maks. çocuk")] public int MaxChildren { get; set; }
    [Display(Name = "Yatak bilgisi")] public string? BedInfo { get; set; }
    [Display(Name = "Taban fiyat")] public decimal BasePrice { get; set; }
    [Display(Name = "Aktif")] public bool IsActive { get; set; } = true;

    public IEnumerable<SelectListItem> Hotels { get; set; } = [];

    public CreateRoomTypeRequest ToCreateRequest() => new(HotelId, Name, Code?.ToUpperInvariant() ?? "",
        Description, BaseCapacity, MaxAdults, MaxChildren, BedInfo, BasePrice);

    public UpdateRoomTypeRequest ToUpdateRequest() => new(Name, Code?.ToUpperInvariant() ?? "",
        Description, BaseCapacity, MaxAdults, MaxChildren, BedInfo, BasePrice, IsActive);

    public static RoomTypeFormModel From(RoomTypeDto t) => new()
    {
        Id = t.Id, HotelId = t.HotelId, Name = t.Name, Code = t.Code, Description = t.Description,
        BaseCapacity = t.BaseCapacity, MaxAdults = t.MaxAdults, MaxChildren = t.MaxChildren,
        BedInfo = t.BedInfo, BasePrice = t.BasePrice, IsActive = t.IsActive,
    };
}
