using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Security;
using HotelOps.Domain.Common;
using HotelOps.Domain.Enums;

namespace HotelOps.Application.Features.Rooms;

/// <summary>
/// Odanın durumunu ELLE (PATCH /rooms/{id}/status) kim, hangi duruma çekebilir?
///
/// Durum makinesi (RoomStatusTransitions) "bu geçiş mantıken mümkün mü?" sorusunu cevaplar.
/// Bu sınıf ise "bu KULLANICI bu geçişi yapabilir mi?" sorusunu cevaplar:
///
///  - Occupied ve Dirty elle verilemez. Bunları sadece check-in / check-out işlemleri yapar (Sprint 7).
///    Aksi halde resepsiyon rezervasyonsuz bir odayı "dolu" gösterebilirdi.
///  - Temizlik geçişleri (Cleaning, Cleaning -> Ready): HousekeepingStaff + yönetim.
///  - Bakım geçişleri (OutOfService, Maintenance, Maintenance -> Ready): MaintenanceStaff + yönetim.
/// </summary>
public static class RoomStatusPolicy
{
    public static readonly RoomStatus[] SystemOnlyStatuses = [RoomStatus.Occupied, RoomStatus.Dirty];

    public static bool IsSystemOnly(RoomStatus target) => SystemOnlyStatuses.Contains(target);

    public static bool CanChange(ICurrentUser user, RoomStatus from, RoomStatus to)
    {
        if (IsSystemOnly(to))
            return false;

        if (user.IsInAnyRole(Roles.Admin, Roles.HotelManager))
            return true;

        return (from, to) switch
        {
            (_, RoomStatus.Cleaning) => user.IsInRole(Roles.HousekeepingStaff),
            (RoomStatus.Cleaning, RoomStatus.Ready) => user.IsInRole(Roles.HousekeepingStaff),
            (_, RoomStatus.OutOfService) => user.IsInRole(Roles.MaintenanceStaff),
            (_, RoomStatus.Maintenance) => user.IsInRole(Roles.MaintenanceStaff),
            (RoomStatus.Maintenance, RoomStatus.Ready) => user.IsInRole(Roles.MaintenanceStaff),
            _ => false,
        };
    }
}
