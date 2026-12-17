using HotelOps.Domain.Common;
using HotelOps.Domain.Enums;

namespace HotelOps.Domain.Entities;

/// <summary>Arıza / bakım kaydı. BlocksRoom = true ise oda satıştan çıkar (OutOfService → Maintenance → Ready).</summary>
public class MaintenanceTicket : AuditableEntity, IHotelScoped
{
    public long HotelId { get; set; }
    public long RoomId { get; set; }
    public Room Room { get; set; } = null!;
    public string Title { get; set; } = null!;
    public string? Description { get; set; }
    public int Priority { get; set; } = 2;
    public bool BlocksRoom { get; set; }
    public MaintenanceStatus Status { get; set; } = MaintenanceStatus.Open;
    public string? AssignedToUserId { get; set; }
    public string? ResolutionNotes { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
}
