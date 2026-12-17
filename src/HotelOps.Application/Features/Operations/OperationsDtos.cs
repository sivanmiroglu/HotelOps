using FluentValidation;
using HotelOps.Application.Common.Models;
using HotelOps.Domain.Enums;

namespace HotelOps.Application.Features.Operations;

public sealed record HousekeepingTaskQuery : PagedQuery
{
    public long? HotelId { get; init; }
    public HousekeepingStatus? Status { get; init; }
    public bool OnlyOpen { get; init; } = true;
    public bool AssignedToMe { get; init; }
}

public sealed record HousekeepingTaskDto(long Id, long HotelId, long RoomId, string RoomNumber, RoomStatus RoomStatus, long? ReservationId,
    HousekeepingTaskType Type, HousekeepingStatus Status, int Priority, string? AssignedToUserId, string? AssignedToName,
    string? Notes, DateOnly ScheduledDate, DateTime? StartedAt, DateTime? CompletedAt);

public sealed record CreateHousekeepingTaskRequest(long RoomId, HousekeepingTaskType Type, int Priority = 2, string? Notes = null, DateOnly? ScheduledDate = null);
public sealed record AssignTaskRequest(string? UserId);

public sealed record MaintenanceTicketQuery : PagedQuery
{
    public long? HotelId { get; init; }
    public MaintenanceStatus? Status { get; init; }
    public bool OnlyOpen { get; init; } = true;
}

public sealed record MaintenanceTicketDto(long Id, long HotelId, long RoomId, string RoomNumber, RoomStatus RoomStatus, string Title,
    string? Description, int Priority, bool BlocksRoom, MaintenanceStatus Status, string? AssignedToUserId, string? AssignedToName,
    string? ResolutionNotes, DateTime CreatedAt, DateTime? StartedAt, DateTime? ResolvedAt);

public sealed record CreateMaintenanceTicketRequest(long RoomId, string Title, string? Description = null, int Priority = 2, bool BlocksRoom = false);
public sealed record ResolveTicketRequest(string? ResolutionNotes);

public sealed class CreateHousekeepingTaskRequestValidator : AbstractValidator<CreateHousekeepingTaskRequest>
{
    public CreateHousekeepingTaskRequestValidator()
    {
        RuleFor(x => x.RoomId).GreaterThan(0);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Priority).InclusiveBetween(1, 3);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class CreateMaintenanceTicketRequestValidator : AbstractValidator<CreateMaintenanceTicketRequest>
{
    public CreateMaintenanceTicketRequestValidator()
    {
        RuleFor(x => x.RoomId).GreaterThan(0);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Priority).InclusiveBetween(1, 3);
    }
}
