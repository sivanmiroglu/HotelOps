using HotelOps.Domain.Enums;

namespace HotelOps.Domain.Rules;

/// <summary>
/// Rezervasyon durum makinesi (Doküman Bölüm 11):
///   Pending   → Confirmed, Cancelled
///   Confirmed → CheckedIn, Cancelled, NoShow
///   CheckedIn → CheckedOut
///   CheckedOut / Cancelled / NoShow → (son durum, değişmez)
/// </summary>
public static class ReservationStatusTransitions
{
    private static readonly Dictionary<ReservationStatus, ReservationStatus[]> Allowed = new()
    {
        [ReservationStatus.Pending] = [ReservationStatus.Confirmed, ReservationStatus.Cancelled],
        [ReservationStatus.Confirmed] = [ReservationStatus.CheckedIn, ReservationStatus.Cancelled, ReservationStatus.NoShow],
        [ReservationStatus.CheckedIn] = [ReservationStatus.CheckedOut],
    };

    public static bool IsAllowed(ReservationStatus from, ReservationStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);

    /// <summary>Odayı (envanteri) bloke eden durumlar: müsaitlik hesabında sayılır.</summary>
    public static readonly ReservationStatus[] Blocking =
        [ReservationStatus.Pending, ReservationStatus.Confirmed, ReservationStatus.CheckedIn];

    public static bool IsEditable(ReservationStatus status) => status is ReservationStatus.Pending or ReservationStatus.Confirmed;
}
