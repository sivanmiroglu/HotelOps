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

public interface IMaintenanceService
{
    Task<PagedResult<MaintenanceTicketDto>> GetListAsync(MaintenanceTicketQuery query, CancellationToken ct = default);
    Task<MaintenanceTicketDto> CreateAsync(CreateMaintenanceTicketRequest request, CancellationToken ct = default);
    Task<MaintenanceTicketDto> StartAsync(long id, CancellationToken ct = default);
    Task<MaintenanceTicketDto> ResolveAsync(long id, ResolveTicketRequest request, CancellationToken ct = default);
    Task<MaintenanceTicketDto> CancelAsync(long id, CancellationToken ct = default);
}

/// <summary>
/// Arıza akışı: kayıt (herhangi bir personel) → BlocksRoom ise oda OutOfService (satıştan çıkar, müsaitlikten düşer)
/// → teknisyen başlatır: oda Maintenance → çözülür: oda Ready.
/// </summary>
public sealed class MaintenanceService(
    IApplicationDbContext db, ICurrentUser currentUser, IHotelClock clock, IUserDirectory users, IAuditService audit,
    IValidator<CreateMaintenanceTicketRequest> createValidator) : IMaintenanceService
{
    private static readonly MaintenanceStatus[] Open = [MaintenanceStatus.Open, MaintenanceStatus.InProgress];

    public async Task<PagedResult<MaintenanceTicketDto>> GetListAsync(MaintenanceTicketQuery query, CancellationToken ct = default)
    {
        var hotelId = currentUser.ResolveHotelFilter(query.HotelId);
        var tickets = db.MaintenanceTickets.AsNoTracking();
        if (hotelId is not null) tickets = tickets.Where(t => t.HotelId == hotelId);
        if (query.Status is not null) tickets = tickets.Where(t => t.Status == query.Status);
        else if (query.OnlyOpen) tickets = tickets.Where(t => Open.Contains(t.Status));
        if (!string.IsNullOrWhiteSpace(query.Search)) tickets = tickets.Where(t => t.Room.RoomNumber.Contains(query.Search) || t.Title.Contains(query.Search));

        var page = await tickets.OrderBy(t => t.Priority).ThenByDescending(t => t.Id).Select(Projection).ToPagedResultAsync(query, ct);
        var names = await users.GetNamesAsync(page.Items.Where(i => i.AssignedToUserId != null).Select(i => i.AssignedToUserId!), ct);
        return page with { Items = page.Items.Select(i => i with { AssignedToName = i.AssignedToUserId is null ? null : names.GetValueOrDefault(i.AssignedToUserId) }).ToList() };
    }

    public async Task<MaintenanceTicketDto> CreateAsync(CreateMaintenanceTicketRequest request, CancellationToken ct = default)
    {
        await createValidator.ValidateAndThrowAppAsync(request, ct);
        var room = await db.Rooms.VisibleTo(currentUser).FirstOrDefaultAsync(r => r.Id == request.RoomId, ct)
                   ?? throw new NotFoundException(nameof(Room), request.RoomId);

        if (request.BlocksRoom)
        {
            if (room.Status == RoomStatus.Occupied)
                throw new BusinessRuleException("An occupied room cannot be taken out of service. Move the guest first.", "room-occupied");
            if (await db.MaintenanceTickets.AnyAsync(t => t.RoomId == room.Id && t.BlocksRoom && Open.Contains(t.Status), ct))
                throw new ConflictException("The room already has an open blocking maintenance ticket.", "duplicate-ticket");
            ChangeRoom(room, RoomStatus.OutOfService);
        }

        var ticket = new MaintenanceTicket
        {
            HotelId = room.HotelId, RoomId = room.Id, Title = request.Title.Trim(), Description = request.Description,
            Priority = request.Priority, BlocksRoom = request.BlocksRoom,
        };
        db.MaintenanceTickets.Add(ticket);
        await db.SaveChangesAsync(ct);
        return await GetAsync(ticket.Id, ct);
    }

    public async Task<MaintenanceTicketDto> StartAsync(long id, CancellationToken ct = default)
    {
        EnsureTechnician();
        var ticket = await FindAsync(id, ct);
        if (ticket.Status != MaintenanceStatus.Open)
            throw new ConflictException($"A {ticket.Status} ticket cannot be started.", "ticket-state");

        ticket.Status = MaintenanceStatus.InProgress;
        ticket.AssignedToUserId = currentUser.UserId;
        ticket.StartedAt = clock.UtcNow;
        if (ticket.BlocksRoom && ticket.Room.Status == RoomStatus.OutOfService)
            ChangeRoom(ticket.Room, RoomStatus.Maintenance);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<MaintenanceTicketDto> ResolveAsync(long id, ResolveTicketRequest request, CancellationToken ct = default)
    {
        EnsureTechnician();
        var ticket = await FindAsync(id, ct);
        if (ticket.Status != MaintenanceStatus.InProgress)
            throw new ConflictException("Only a ticket in progress can be resolved.", "ticket-state");

        ticket.Status = MaintenanceStatus.Resolved;
        ticket.ResolutionNotes = request.ResolutionNotes;
        ticket.ResolvedAt = clock.UtcNow;
        if (ticket.BlocksRoom && ticket.Room.Status == RoomStatus.Maintenance)
            ChangeRoom(ticket.Room, RoomStatus.Ready);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<MaintenanceTicketDto> CancelAsync(long id, CancellationToken ct = default)
    {
        if (!currentUser.IsInAnyRole(Roles.Admin, Roles.HotelManager))
            throw new ForbiddenException("Only managers can cancel maintenance tickets.");
        var ticket = await FindAsync(id, ct);
        if (!Open.Contains(ticket.Status))
            throw new ConflictException($"The ticket is already {ticket.Status}.", "ticket-state");

        ticket.Status = MaintenanceStatus.Cancelled;
        // Oda durum makinesinde OutOfService → Ready yok; Maintenance üzerinden geri alınır.
        if (ticket.BlocksRoom && ticket.Room.Status == RoomStatus.OutOfService)
            ChangeRoom(ticket.Room, RoomStatus.Maintenance);
        if (ticket.BlocksRoom && ticket.Room.Status == RoomStatus.Maintenance)
            ChangeRoom(ticket.Room, RoomStatus.Ready);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    private void EnsureTechnician()
    {
        if (!currentUser.IsInAnyRole(Roles.Admin, Roles.HotelManager, Roles.MaintenanceStaff))
            throw new ForbiddenException("Only maintenance staff can work on tickets.");
    }

    private void ChangeRoom(Room room, RoomStatus target)
    {
        var from = room.Status;
        room.ChangeStatus(target);
        audit.Add("StatusChanged", nameof(Room), room.Id, room.HotelId, new { Status = from }, new { room.Status });
    }

    private async Task<MaintenanceTicket> FindAsync(long id, CancellationToken ct) =>
        await db.MaintenanceTickets.VisibleTo(currentUser).Include(t => t.Room).FirstOrDefaultAsync(t => t.Id == id, ct)
        ?? throw new NotFoundException(nameof(MaintenanceTicket), id);

    private async Task<MaintenanceTicketDto> GetAsync(long id, CancellationToken ct)
    {
        var t = await db.MaintenanceTickets.AsNoTracking().Where(x => x.Id == id).Select(Projection).FirstAsync(ct);
        if (t.AssignedToUserId is null) return t;
        var names = await users.GetNamesAsync([t.AssignedToUserId], ct);
        return t with { AssignedToName = names.GetValueOrDefault(t.AssignedToUserId) };
    }

    private static readonly System.Linq.Expressions.Expression<Func<MaintenanceTicket, MaintenanceTicketDto>> Projection = t =>
        new MaintenanceTicketDto(t.Id, t.HotelId, t.RoomId, t.Room.RoomNumber, t.Room.Status, t.Title, t.Description, t.Priority, t.BlocksRoom,
            t.Status, t.AssignedToUserId, null, t.ResolutionNotes, t.CreatedAt, t.StartedAt, t.ResolvedAt);
}
