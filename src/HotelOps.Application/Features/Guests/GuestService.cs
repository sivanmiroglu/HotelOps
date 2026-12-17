using FluentValidation;
using HotelOps.Application.Common.Exceptions;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Models;
using HotelOps.Application.Common.Validation;
using HotelOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelOps.Application.Features.Guests;

public interface IGuestService
{
    Task<PagedResult<GuestDto>> GetListAsync(GuestListQuery query, CancellationToken ct = default);
    Task<GuestDto> GetByIdAsync(long id, CancellationToken ct = default);
    Task<GuestDto> CreateAsync(GuestRequest request, CancellationToken ct = default);
    Task<GuestDto> UpdateAsync(long id, GuestRequest request, CancellationToken ct = default);
    Task DeleteAsync(long id, CancellationToken ct = default);
}

public sealed class GuestService(
    IApplicationDbContext db,
    IValidator<GuestRequest> validator,
    ILogger<GuestService> logger) : IGuestService
{
    public async Task<PagedResult<GuestDto>> GetListAsync(GuestListQuery query, CancellationToken ct = default)
    {
        var guests = db.Guests.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            // Ad, soyad, "Ad Soyad", e-posta, telefon veya kimlik no ile arama (resepsiyonda en sık ihtiyaç).
            guests = guests.Where(g =>
                g.FirstName.Contains(s) || g.LastName.Contains(s) || (g.FirstName + " " + g.LastName).Contains(s) ||
                (g.Email != null && g.Email.Contains(s)) || (g.Phone != null && g.Phone.Contains(s)) ||
                g.IdentityNumber == s);
        }

        guests = (query.SortBy?.ToLowerInvariant(), query.IsDescending) switch
        {
            ("createdat", false) => guests.OrderBy(g => g.CreatedAt),
            ("createdat", true) => guests.OrderByDescending(g => g.CreatedAt),
            ("lastname", true) => guests.OrderByDescending(g => g.LastName).ThenByDescending(g => g.FirstName),
            _ => guests.OrderBy(g => g.LastName).ThenBy(g => g.FirstName),
        };

        return await guests.Select(GuestDto.Projection).ToPagedResultAsync(query, ct);
    }

    public async Task<GuestDto> GetByIdAsync(long id, CancellationToken ct = default) =>
        await db.Guests.AsNoTracking().Where(g => g.Id == id).Select(GuestDto.Projection).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException(nameof(Guest), id);

    public async Task<GuestDto> CreateAsync(GuestRequest request, CancellationToken ct = default)
    {
        await validator.ValidateAndThrowAppAsync(request, ct);

        var guest = new Guest();
        Apply(guest, request, keepIdentityWhenEmpty: false);
        db.Guests.Add(guest);
        await db.SaveChangesAsync(ct);

        // Kimlik numarası LOGLANMAZ, sadece Id.
        logger.LogInformation("Guest {GuestId} created", guest.Id);
        return await GetByIdAsync(guest.Id, ct);
    }

    public async Task<GuestDto> UpdateAsync(long id, GuestRequest request, CancellationToken ct = default)
    {
        await validator.ValidateAndThrowAppAsync(request, ct);

        var guest = await db.Guests.FirstOrDefaultAsync(g => g.Id == id, ct) ?? throw new NotFoundException(nameof(Guest), id);
        Apply(guest, request, keepIdentityWhenEmpty: true);
        await db.SaveChangesAsync(ct);

        return await GetByIdAsync(id, ct);
    }

    /// <summary>Soft delete: kayıt kalır, IsDeleted = true olur (AuditableEntityInterceptor yapar).</summary>
    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        var guest = await db.Guests.FirstOrDefaultAsync(g => g.Id == id, ct) ?? throw new NotFoundException(nameof(Guest), id);
        db.Guests.Remove(guest);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Guest {GuestId} soft-deleted", id);
    }

    private static void Apply(Guest g, GuestRequest r, bool keepIdentityWhenEmpty)
    {
        g.FirstName = r.FirstName.Trim();
        g.LastName = r.LastName.Trim();
        g.Email = Clean(r.Email)?.ToLowerInvariant();
        g.Phone = Clean(r.Phone);
        g.Nationality = Clean(r.Nationality);
        g.BirthDate = r.BirthDate;
        g.Address = Clean(r.Address);
        g.Notes = Clean(r.Notes);

        if (!keepIdentityWhenEmpty || !string.IsNullOrWhiteSpace(r.IdentityNumber))
        {
            g.IdentityType = r.IdentityType;
            g.IdentityNumber = Clean(r.IdentityNumber);
        }
        else if (r.IdentityType is not null)
        {
            g.IdentityType = r.IdentityType;
        }
    }

    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}
