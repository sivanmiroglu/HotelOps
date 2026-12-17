using HotelOps.Domain.Common;
using HotelOps.Domain.Enums;
using HotelOps.Domain.Exceptions;
using HotelOps.Domain.Rules;

namespace HotelOps.Domain.Entities;

/// <summary>Fiziksel oda (Doküman 13.4, FR-005).</summary>
public class Room : AuditableEntity, IHotelScoped
{
    public long HotelId { get; set; }
    public Hotel Hotel { get; set; } = null!;

    public long RoomTypeId { get; set; }
    public RoomType RoomType { get; set; } = null!;

    /// <summary>Otel içinde benzersiz oda numarası (BR-ROOM-001).</summary>
    public string RoomNumber { get; set; } = null!;

    public string? Floor { get; set; }

    /// <summary>
    /// Dışarıdan doğrudan atanamaz (private set). Değiştirmenin tek yolu ChangeStatus():
    /// böylece durum makinesi kuralları hiçbir yerde atlanamaz.
    /// </summary>
    public RoomStatus Status { get; private set; } = RoomStatus.Ready;

    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }

    /// <summary>
    /// Concurrency token (Doküman Bölüm 43). SQL Server her UPDATE'te bu değeri otomatik değiştirir.
    /// EF Core UPDATE sorgusuna "WHERE RowVersion = @eski" ekler; arada biri kaydı değiştirmişse
    /// 0 satır güncellenir ve DbUpdateConcurrencyException fırlar -> 409.
    /// </summary>
    public byte[] RowVersion { get; set; } = [];

    public void ChangeStatus(RoomStatus newStatus)
    {
        if (newStatus == Status)
            return;

        if (!RoomStatusTransitions.IsAllowed(Status, newStatus))
            throw new InvalidStateTransitionException(nameof(Room), Status, newStatus);

        Status = newStatus;
    }

    /// <summary>BR-ROOM-002: OutOfService/Maintenance odalar rezervasyona atanamaz.</summary>
    public bool IsSellable => IsActive && Status is not (RoomStatus.OutOfService or RoomStatus.Maintenance);
}
