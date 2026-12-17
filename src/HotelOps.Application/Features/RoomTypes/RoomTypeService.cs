using HotelOps.Application.Common.Exceptions;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Models;
using FluentValidation;
using HotelOps.Application.Common.Security;
using HotelOps.Application.Common.Validation;
using HotelOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelOps.Application.Features.RoomTypes;

public interface IRoomTypeService
{
    Task<PagedResult<RoomTypeDto>> GetListAsync(RoomTypeListQuery query, CancellationToken ct = default);
    Task<RoomTypeDto> GetByIdAsync(long id, CancellationToken ct = default);
    Task<RoomTypeDto> CreateAsync(CreateRoomTypeRequest request, CancellationToken ct = default);
    Task<RoomTypeDto> UpdateAsync(long id, UpdateRoomTypeRequest request, CancellationToken ct = default);
    Task DeactivateAsync(long id, CancellationToken ct = default);
}

public sealed class RoomTypeService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IValidator<CreateRoomTypeRequest> createValidator,
    IValidator<UpdateRoomTypeRequest> updateValidator,
    ILogger<RoomTypeService> logger) : IRoomTypeService
{
    public async Task<PagedResult<RoomTypeDto>> GetListAsync(RoomTypeListQuery query, CancellationToken ct = default)
    {
        var hotelId = currentUser.ResolveHotelFilter(query.HotelId);

        var roomTypes = db.RoomTypes.AsNoTracking();
        if (hotelId is not null)
            roomTypes = roomTypes.Where(t => t.HotelId == hotelId);
        if (!query.IncludeInactive)
            roomTypes = roomTypes.Where(t => t.IsActive);
        if (!string.IsNullOrWhiteSpace(query.Search))
            roomTypes = roomTypes.Where(t => t.Name.Contains(query.Search) || t.Code.Contains(query.Search));

        roomTypes = (query.SortBy?.ToLowerInvariant(), query.IsDescending) switch
        {
            ("code", false) => roomTypes.OrderBy(t => t.Code),
            ("code", true) => roomTypes.OrderByDescending(t => t.Code),
            ("baseprice", false) => roomTypes.OrderBy(t => t.BasePrice),
            ("baseprice", true) => roomTypes.OrderByDescending(t => t.BasePrice),
            ("name", true) => roomTypes.OrderByDescending(t => t.Name),
            _ => roomTypes.OrderBy(t => t.HotelId).ThenBy(t => t.Name),
        };

        return await roomTypes.Select(RoomTypeDto.Projection).ToPagedResultAsync(query, ct);
    }

    public async Task<RoomTypeDto> GetByIdAsync(long id, CancellationToken ct = default) =>
        await db.RoomTypes.AsNoTracking()
            .VisibleTo(currentUser)
            .Where(t => t.Id == id)
            .Select(RoomTypeDto.Projection)
            .FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(RoomType), id);

    public async Task<RoomTypeDto> CreateAsync(CreateRoomTypeRequest request, CancellationToken ct = default)
    {
        await createValidator.ValidateAndThrowAppAsync(request, ct);
        currentUser.EnsureCanAccessHotel(request.HotelId);

        if (!await db.Hotels.AnyAsync(h => h.Id == request.HotelId && h.IsActive, ct))
            throw new NotFoundException(nameof(Hotel), request.HotelId);

        await EnsureCodeIsUniqueAsync(request.HotelId, request.Code, excludeId: null, ct);

        var roomType = new RoomType { HotelId = request.HotelId };
        Apply(roomType, request);
        db.RoomTypes.Add(roomType);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Room type {RoomTypeCode} created in hotel {HotelId}", roomType.Code, roomType.HotelId);
        return await GetByIdAsync(roomType.Id, ct);
    }

    public async Task<RoomTypeDto> UpdateAsync(long id, UpdateRoomTypeRequest request, CancellationToken ct = default)
    {
        await updateValidator.ValidateAndThrowAppAsync(request, ct);
        var roomType = await FindTrackedAsync(id, ct);

        await EnsureCodeIsUniqueAsync(roomType.HotelId, request.Code, excludeId: id, ct);

        if (!request.IsActive && roomType.IsActive)
            await EnsureNoActiveRoomsAsync(id, ct);

        Apply(roomType, request);
        roomType.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);

        return await GetByIdAsync(id, ct);
    }

    /// <summary>Doküman Bölüm 22: DELETE oda tipini pasif yapar.</summary>
    public async Task DeactivateAsync(long id, CancellationToken ct = default)
    {
        var roomType = await FindTrackedAsync(id, ct);
        await EnsureNoActiveRoomsAsync(id, ct);

        roomType.IsActive = false;
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Room type {RoomTypeId} deactivated", id);
    }

    private async Task<RoomType> FindTrackedAsync(long id, CancellationToken ct) =>
        await db.RoomTypes.VisibleTo(currentUser).FirstOrDefaultAsync(t => t.Id == id, ct)
        ?? throw new NotFoundException(nameof(RoomType), id);

    /// <summary>Aktif odası olan bir oda tipi pasif yapılamaz; önce odalar başka tipe taşınmalı veya pasif yapılmalı.</summary>
    private async Task EnsureNoActiveRoomsAsync(long roomTypeId, CancellationToken ct)
    {
        var activeRooms = await db.Rooms.CountAsync(r => r.RoomTypeId == roomTypeId && r.IsActive, ct);
        if (activeRooms > 0)
            throw new BusinessRuleException(
                $"Room type has {activeRooms} active room(s). Deactivate or move them first.", "room-type-in-use");
    }

    private async Task EnsureCodeIsUniqueAsync(long hotelId, string code, long? excludeId, CancellationToken ct)
    {
        if (await db.RoomTypes.AnyAsync(t => t.HotelId == hotelId && t.Code == code && t.Id != excludeId, ct))
            throw new ConflictException($"Room type code '{code}' already exists in this hotel.", "duplicate-room-type-code");
    }

    private static void Apply(RoomType t, IRoomTypeFields r)
    {
        t.Name = r.Name.Trim();
        t.Code = r.Code.Trim();
        t.Description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
        t.BaseCapacity = r.BaseCapacity;
        t.MaxAdults = r.MaxAdults;
        t.MaxChildren = r.MaxChildren;
        t.BedInfo = string.IsNullOrWhiteSpace(r.BedInfo) ? null : r.BedInfo.Trim();
        t.BasePrice = r.BasePrice;
    }
}
