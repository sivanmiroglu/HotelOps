using FluentValidation;
using HotelOps.Application.Common.Exceptions;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Models;
using HotelOps.Application.Common.Security;
using HotelOps.Application.Common.Time;
using HotelOps.Application.Common.Validation;
using HotelOps.Application.Features.Audit;
using HotelOps.Domain.Common;
using HotelOps.Domain.Entities;
using HotelOps.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelOps.Application.Features.Operations;

public interface IHousekeepingService
{
    Task<PagedResult<HousekeepingTaskDto>> GetListAsync(HousekeepingTaskQuery query, CancellationToken ct = default);
    Task<HousekeepingTaskDto> CreateAsync(CreateHousekeepingTaskRequest request, CancellationToken ct = default);
    Task<HousekeepingTaskDto> AssignAsync(long id, AssignTaskRequest request, CancellationToken ct = default);
    Task<HousekeepingTaskDto> StartAsync(long id, CancellationToken ct = default);
    Task<HousekeepingTaskDto> CompleteAsync(long id, CancellationToken ct = default);
    Task<HousekeepingTaskDto> CancelAsync(long id, CancellationToken ct = default);
}

/// <summary>
/// Temizlik akışı (Doküman Bölüm 15): check-out → oda Dirty + görev Pending → (atama) → Start: oda Cleaning → Complete: oda Ready.
/// Personel sadece kendine atanmış (veya atanmamış) görevi başlatabilir.
/// </summary>
public sealed class HousekeepingService(
    IApplicationDbContext db, ICurrentUser currentUser, IHotelClock clock, IUserDirectory users, IAuditService audit,
    IValidator<CreateHousekeepingTaskRequest> createValidator) : IHousekeepingService
{
    private static readonly HousekeepingStatus[] Open = [HousekeepingStatus.Pending, HousekeepingStatus.Assigned, HousekeepingStatus.InProgress];

    public async Task<PagedResult<HousekeepingTaskDto>> GetListAsync(HousekeepingTaskQuery query, CancellationToken ct = default)
    {
        var hotelId = currentUser.ResolveHotelFilter(query.HotelId);
        var tasks = db.HousekeepingTasks.AsNoTracking();
        if (hotelId is not null) tasks = tasks.Where(t => t.HotelId == hotelId);
        if (query.Status is not null) tasks = tasks.Where(t => t.Status == query.Status);
        else if (query.OnlyOpen) tasks = tasks.Where(t => Open.Contains(t.Status));
        if (query.AssignedToMe) tasks = tasks.Where(t => t.AssignedToUserId == currentUser.UserId);
        if (!string.IsNullOrWhiteSpace(query.Search)) tasks = tasks.Where(t => t.Room.RoomNumber.Contains(query.Search));

        var page = await tasks.OrderBy(t => t.Priority).ThenBy(t => t.ScheduledDate).ThenBy(t => t.Id)
            .Select(t => new HousekeepingTaskDto(t.Id, t.HotelId, t.RoomId, t.Room.RoomNumber, t.Room.Status, t.ReservationId, t.Type, t.Status,
                t.Priority, t.AssignedToUserId, null, t.Notes, t.ScheduledDate, t.StartedAt, t.CompletedAt))
            .ToPagedResultAsync(query, ct);

        var names = await users.GetNamesAsync(page.Items.Where(i => i.AssignedToUserId != null).Select(i => i.AssignedToUserId!), ct);
        return page with { Items = page.Items.Select(i => i with { AssignedToName = i.AssignedToUserId is null ? null : names.GetValueOrDefault(i.AssignedToUserId) }).ToList() };
    }

    public async Task<HousekeepingTaskDto> CreateAsync(CreateHousekeepingTaskRequest request, CancellationToken ct = default)
    {
        await createValidator.ValidateAndThrowAppAsync(request, ct);
        var room = await db.Rooms.AsNoTracking().VisibleTo(currentUser).FirstOrDefaultAsync(r => r.Id == request.RoomId, ct)
                   ?? throw new NotFoundException(nameof(Room), request.RoomId);
        var task = new HousekeepingTask
        {
            HotelId = room.HotelId, RoomId = room.Id, Type = request.Type, Priority = request.Priority, Notes = request.Notes,
            ScheduledDate = request.ScheduledDate ?? await clock.TodayAsync(room.HotelId, ct),
        };
        db.HousekeepingTasks.Add(task);
        await db.SaveChangesAsync(ct);
        return await GetAsync(task.Id, ct);
    }

    public async Task<HousekeepingTaskDto> AssignAsync(long id, AssignTaskRequest request, CancellationToken ct = default)
    {
        var task = await FindAsync(id, ct);
        EnsureOpen(task);
        if (task.Status == HousekeepingStatus.InProgress)
            throw new ConflictException("A task in progress cannot be reassigned.", "task-state");

        if (request.UserId is { Length: > 0 } userId)
        {
            var staff = await users.GetHotelUsersInRoleAsync(task.HotelId, Roles.HousekeepingStaff, ct);
            if (staff.All(s => s.Id != userId))
                throw new BusinessRuleException("The user is not a housekeeping staff member of this hotel.", "invalid-assignee");
            task.AssignedToUserId = userId;
            task.Status = HousekeepingStatus.Assigned;
        }
        else
        {
            task.AssignedToUserId = null;
            task.Status = HousekeepingStatus.Pending;
        }
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<HousekeepingTaskDto> StartAsync(long id, CancellationToken ct = default)
    {
        var task = await FindAsync(id, ct, withRoom: true);
        if (task.Status is not (HousekeepingStatus.Pending or HousekeepingStatus.Assigned))
            throw new ConflictException($"A {task.Status} task cannot be started.", "task-state");
        EnsureCanWork(task);

        task.AssignedToUserId ??= currentUser.UserId;
        task.Status = HousekeepingStatus.InProgress;
        task.StartedAt = clock.UtcNow;
        if (task.Room.Status == RoomStatus.Dirty)
            ChangeRoom(task.Room, RoomStatus.Cleaning);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<HousekeepingTaskDto> CompleteAsync(long id, CancellationToken ct = default)
    {
        var task = await FindAsync(id, ct, withRoom: true);
        if (task.Status != HousekeepingStatus.InProgress)
            throw new ConflictException("Only a task in progress can be completed.", "task-state");
        EnsureCanWork(task);

        task.Status = HousekeepingStatus.Completed;
        task.CompletedAt = clock.UtcNow;
        if (task.Room.Status == RoomStatus.Cleaning)
            ChangeRoom(task.Room, RoomStatus.Ready);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<HousekeepingTaskDto> CancelAsync(long id, CancellationToken ct = default)
    {
        if (!currentUser.IsInAnyRole(Roles.Admin, Roles.HotelManager))
            throw new ForbiddenException("Only managers can cancel housekeeping tasks.");
        var task = await FindAsync(id, ct);
        EnsureOpen(task);
        task.Status = HousekeepingStatus.Cancelled;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    private void ChangeRoom(Room room, RoomStatus target)
    {
        var from = room.Status;
        room.ChangeStatus(target);
        audit.Add("StatusChanged", nameof(Room), room.Id, room.HotelId, new { Status = from }, new { room.Status });
    }

    private void EnsureCanWork(HousekeepingTask task)
    {
        if (currentUser.IsInAnyRole(Roles.Admin, Roles.HotelManager))
            return;
        if (!currentUser.IsInRole(Roles.HousekeepingStaff))
            throw new ForbiddenException("Only housekeeping staff can work on cleaning tasks.");
        if (task.AssignedToUserId is not null && task.AssignedToUserId != currentUser.UserId)
            throw new ForbiddenException("This task is assigned to another staff member.");
    }

    private static void EnsureOpen(HousekeepingTask task)
    {
        if (!Open.Contains(task.Status))
            throw new ConflictException($"The task is already {task.Status}.", "task-state");
    }

    private async Task<HousekeepingTask> FindAsync(long id, CancellationToken ct, bool withRoom = false)
    {
        IQueryable<HousekeepingTask> q = db.HousekeepingTasks.VisibleTo(currentUser);
        if (withRoom) q = q.Include(t => t.Room);
        return await q.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException(nameof(HousekeepingTask), id);
    }

    private async Task<HousekeepingTaskDto> GetAsync(long id, CancellationToken ct)
    {
        var t = await db.HousekeepingTasks.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new HousekeepingTaskDto(x.Id, x.HotelId, x.RoomId, x.Room.RoomNumber, x.Room.Status, x.ReservationId, x.Type, x.Status,
                x.Priority, x.AssignedToUserId, null, x.Notes, x.ScheduledDate, x.StartedAt, x.CompletedAt))
            .FirstAsync(ct);
        if (t.AssignedToUserId is null) return t;
        var names = await users.GetNamesAsync([t.AssignedToUserId], ct);
        return t with { AssignedToName = names.GetValueOrDefault(t.AssignedToUserId) };
    }
}
