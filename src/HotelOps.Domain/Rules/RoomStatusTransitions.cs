using HotelOps.Domain.Enums;

namespace HotelOps.Domain.Rules;

/// <summary>
/// Oda durum makinesi (Doküman 5.2).
///
///   Ready ──► Occupied ──► Dirty ──► Cleaning ──► Ready
///     │                      │
///     ▼                      ▼
///   OutOfService ◄───────────┘        (temizlikte hasar fark edildi)
///     │
///     ▼
///   Maintenance ──► Ready
///
/// Kuralları tek bir tabloda tutuyoruz. Her yerde "if (status == ...)" yazmak yerine
/// IsAllowed() çağrılır, yeni bir geçiş gerekirse sadece burası değişir.
/// </summary>
public static class RoomStatusTransitions
{
    private static readonly Dictionary<RoomStatus, RoomStatus[]> Allowed = new()
    {
        [RoomStatus.Ready] = [RoomStatus.Occupied, RoomStatus.OutOfService],
        [RoomStatus.Occupied] = [RoomStatus.Dirty],
        [RoomStatus.Dirty] = [RoomStatus.Cleaning, RoomStatus.OutOfService],
        [RoomStatus.Cleaning] = [RoomStatus.Ready],
        [RoomStatus.OutOfService] = [RoomStatus.Maintenance],
        [RoomStatus.Maintenance] = [RoomStatus.Ready],
    };

    public static bool IsAllowed(RoomStatus from, RoomStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);

    public static IReadOnlyList<RoomStatus> AllowedTargets(RoomStatus from) =>
        Allowed.TryGetValue(from, out var targets) ? targets : [];
}
