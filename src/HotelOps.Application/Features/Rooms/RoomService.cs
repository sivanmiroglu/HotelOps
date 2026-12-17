using HotelOps.Application.Features.Audit;
using HotelOps.Application.Common.Exceptions;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Models;
using FluentValidation;
using HotelOps.Application.Common.Security;
using HotelOps.Application.Common.Validation;
using HotelOps.Domain.Entities;
using HotelOps.Domain.Enums;
using HotelOps.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelOps.Application.Features.Rooms;

public interface IRoomService
{
    Task<PagedResult<RoomDto>> GetListAsync(RoomListQuery query, CancellationToken ct = default);
    Task<RoomDto> GetByIdAsync(long id, CancellationToken ct = default);
    Task<RoomDto> CreateAsync(CreateRoomRequest request, CancellationToken ct = default);
    Task<RoomDto> UpdateAsync(long id, UpdateRoomRequest request, CancellationToken ct = default);
    Task<RoomDto> ChangeStatusAsync(long id, ChangeRoomStatusRequest request, CancellationToken ct = default);

    /// <summary>Kullanıcının bu odayı elle çekebileceği durumlar (MVC'de butonları göstermek için).</summary>
    IReadOnlyList<RoomStatus> GetAllowedManualTransitions(RoomStatus current);
}

public sealed class RoomService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IValidator<CreateRoomRequest> createValidator,
    IValidator<UpdateRoomRequest> updateValidator,
    IValidator<ChangeRoomStatusRequest> statusValidator,
    IAuditService audit,
    ILogger<RoomService> logger) : IRoomService
{
    public async Task<PagedResult<RoomDto>> GetListAsync(RoomListQuery query, CancellationToken ct = default)
    {
        var hotelId = currentUser.ResolveHotelFilter(query.HotelId);

        var rooms = db.Rooms.AsNoTracking();
        if (hotelId is not null)
            rooms = rooms.Where(r => r.HotelId == hotelId);
        if (query.RoomTypeId is not null)
            rooms = rooms.Where(r => r.RoomTypeId == query.RoomTypeId);
        if (query.Status is not null)
            rooms = rooms.Where(r => r.Status == query.Status);
        if (!string.IsNullOrWhiteSpace(query.Floor))
            rooms = rooms.Where(r => r.Floor == query.Floor);
        if (!query.IncludeInactive)
            rooms = rooms.Where(r => r.IsActive);
        if (!string.IsNullOrWhiteSpace(query.Search))
            rooms = rooms.Where(r => r.RoomNumber.Contains(query.Search) || r.RoomType.Name.Contains(query.Search));

        rooms = (query.SortBy?.ToLowerInvariant(), query.IsDescending) switch
        {
            ("status", false) => rooms.OrderBy(r => r.Status).ThenBy(r => r.RoomNumber),
            ("status", true) => rooms.OrderByDescending(r => r.Status).ThenBy(r => r.RoomNumber),
            ("roomtype", false) => rooms.OrderBy(r => r.RoomType.Name).ThenBy(r => r.RoomNumber),
            ("roomtype", true) => rooms.OrderByDescending(r => r.RoomType.Name).ThenBy(r => r.RoomNumber),
            ("roomnumber", true) => rooms.OrderByDescending(r => r.HotelId).ThenByDescending(r => r.RoomNumber),
            _ => rooms.OrderBy(r => r.HotelId).ThenBy(r => r.RoomNumber),
        };

        return await rooms.Select(RoomDto.Projection).ToPagedResultAsync(query, ct);
    }

    public async Task<RoomDto> GetByIdAsync(long id, CancellationToken ct = default) =>
        await db.Rooms.AsNoTracking()
            .VisibleTo(currentUser)
            .Where(r => r.Id == id)
            .Select(RoomDto.Projection)
            .FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(Room), id);

    public async Task<RoomDto> CreateAsync(CreateRoomRequest request, CancellationToken ct = default)
    {
        await createValidator.ValidateAndThrowAppAsync(request, ct);
        currentUser.EnsureCanAccessHotel(request.HotelId);
        await EnsureRoomTypeBelongsToHotelAsync(request.HotelId, request.RoomTypeId, ct);
        await EnsureRoomNumberIsUniqueAsync(request.HotelId, request.RoomNumber, excludeId: null, ct);

        var room = new Room
        {
            HotelId = request.HotelId,
            RoomTypeId = request.RoomTypeId,
            RoomNumber = request.RoomNumber.Trim(),
            Floor = Normalize(request.Floor),
            Notes = Normalize(request.Notes),
        };
        db.Rooms.Add(room);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Room {RoomNumber} created in hotel {HotelId}", room.RoomNumber, room.HotelId);
        return await GetByIdAsync(room.Id, ct);
    }

    public async Task<RoomDto> UpdateAsync(long id, UpdateRoomRequest request, CancellationToken ct = default)
    {
        await updateValidator.ValidateAndThrowAppAsync(request, ct);
        var room = await FindTrackedAsync(id, ct);
        ApplyClientRowVersion(room, request.RowVersion);

        if (room.RoomTypeId != request.RoomTypeId)
            await EnsureRoomTypeBelongsToHotelAsync(room.HotelId, request.RoomTypeId, ct);
        await EnsureRoomNumberIsUniqueAsync(room.HotelId, request.RoomNumber, excludeId: id, ct);

        if (!request.IsActive && room.Status == RoomStatus.Occupied)
            throw new BusinessRuleException("An occupied room cannot be deactivated.", "room-occupied");

        room.RoomTypeId = request.RoomTypeId;
        room.RoomNumber = request.RoomNumber.Trim();
        room.Floor = Normalize(request.Floor);
        room.IsActive = request.IsActive;
        room.Notes = Normalize(request.Notes);

        // RowVersion eşleşmezse burada DbUpdateConcurrencyException fırlar -> 409.
        await db.SaveChangesAsync(ct);

        return await GetByIdAsync(id, ct);
    }

    public async Task<RoomDto> ChangeStatusAsync(long id, ChangeRoomStatusRequest request, CancellationToken ct = default)
    {
        await statusValidator.ValidateAndThrowAppAsync(request, ct);
        var room = await FindTrackedAsync(id, ct);
        if (request.RowVersion is not null)
            ApplyClientRowVersion(room, request.RowVersion);

        var from = room.Status;
        if (from == request.Status)
            return await GetByIdAsync(id, ct);

        if (RoomStatusPolicy.IsSystemOnly(request.Status))
            throw new BusinessRuleException(
                $"Room status '{request.Status}' is set automatically by check-in / check-out.", "system-managed-status");

        if (!RoomStatusPolicy.CanChange(currentUser, from, request.Status))
            throw new ForbiddenException($"Your role cannot change a room from {from} to {request.Status}.");

        // Durum makinesi kuralı Domain'de: izin verilmeyen geçişte InvalidStateTransitionException (409).
        room.ChangeStatus(request.Status);
        audit.Add("StatusChanged", nameof(Room), room.Id, room.HotelId, new { Status = from }, new { room.Status });
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Room {RoomNumber} status changed from {From} to {To} by {UserId}",
            room.RoomNumber, from, request.Status, currentUser.UserId);

        return await GetByIdAsync(id, ct);
    }

    public IReadOnlyList<RoomStatus> GetAllowedManualTransitions(RoomStatus current) =>
        RoomStatusTransitions.AllowedTargets(current)
            .Where(target => RoomStatusPolicy.CanChange(currentUser, current, target))
            .ToArray();

    private async Task<Room> FindTrackedAsync(long id, CancellationToken ct) =>
        await db.Rooms.VisibleTo(currentUser).FirstOrDefaultAsync(r => r.Id == id, ct)
        ?? throw new NotFoundException(nameof(Room), id);

    /// <summary>
    /// İstemcinin okuduğu RowVersion'ı EF Core'a "orijinal değer" olarak veriyoruz.
    /// EF Core UPDATE sorgusunu "... WHERE Id = @id AND RowVersion = @clientRowVersion" şeklinde üretir.
    /// Kullanıcı formu açtıktan sonra başka biri odayı değiştirdiyse hiçbir satır güncellenmez ve
    /// "son yazan kazanır" yerine 409 Conflict alırız (Doküman Bölüm 43).
    /// </summary>
    private void ApplyClientRowVersion(Room room, string rowVersionBase64) =>
        db.Entry(room).Property(r => r.RowVersion).OriginalValue = Convert.FromBase64String(rowVersionBase64);

    private async Task EnsureRoomTypeBelongsToHotelAsync(long hotelId, long roomTypeId, CancellationToken ct)
    {
        var ok = await db.RoomTypes.AnyAsync(t => t.Id == roomTypeId && t.HotelId == hotelId && t.IsActive, ct);
        if (!ok)
            throw new BusinessRuleException("Room type does not exist in this hotel or is inactive.", "invalid-room-type");
    }

    /// <summary>BR-ROOM-001: Aynı otelde oda numarası benzersiz olmalıdır.</summary>
    private async Task EnsureRoomNumberIsUniqueAsync(long hotelId, string roomNumber, long? excludeId, CancellationToken ct)
    {
        var number = roomNumber.Trim();
        if (await db.Rooms.AnyAsync(r => r.HotelId == hotelId && r.RoomNumber == number && r.Id != excludeId, ct))
            throw new ConflictException($"Room number '{number}' already exists in this hotel.", "duplicate-room-number");
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
