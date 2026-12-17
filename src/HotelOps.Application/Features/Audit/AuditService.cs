using System.Linq.Expressions;
using System.Text.Json;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Models;
using HotelOps.Application.Common.Security;
using HotelOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HotelOps.Application.Features.Audit;

public sealed record AuditLogDto(long Id, long? HotelId, string? UserEmail, string Action, string EntityName, string EntityId,
    string? OldValues, string? NewValues, DateTime CreatedAt)
{
    public static readonly Expression<Func<AuditLog, AuditLogDto>> Projection = a =>
        new AuditLogDto(a.Id, a.HotelId, a.UserEmail, a.Action, a.EntityName, a.EntityId, a.OldValues, a.NewValues, a.CreatedAt);
}

public sealed record AuditLogQuery : PagedQuery
{
    public long? HotelId { get; init; }
    public string? EntityName { get; init; }
    public string? EntityId { get; init; }
    public string? Action { get; init; }
}

public interface IAuditService
{
    /// <summary>
    /// Audit kaydını DbContext'e EKLER, kaydetmez. Asıl işlemle aynı SaveChanges'ta yazılır:
    /// işlem başarısız olursa audit kaydı da oluşmaz (tutarlılık).
    /// </summary>
    void Add(string action, string entityName, object entityId, long? hotelId, object? oldValues = null, object? newValues = null);

    Task<PagedResult<AuditLogDto>> GetListAsync(AuditLogQuery query, CancellationToken ct = default);
}

public sealed class AuditService(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time) : IAuditService
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    public void Add(string action, string entityName, object entityId, long? hotelId, object? oldValues = null, object? newValues = null) =>
        db.AuditLogs.Add(new AuditLog
        {
            HotelId = hotelId,
            UserId = currentUser.UserId,
            UserEmail = currentUser.Email,
            Action = action,
            EntityName = entityName,
            EntityId = entityId.ToString()!,
            OldValues = oldValues is null ? null : JsonSerializer.Serialize(oldValues, Json),
            NewValues = newValues is null ? null : JsonSerializer.Serialize(newValues, Json),
            CreatedAt = time.GetUtcNow().UtcDateTime,
        });

    public async Task<PagedResult<AuditLogDto>> GetListAsync(AuditLogQuery query, CancellationToken ct = default)
    {
        var hotelId = currentUser.ResolveHotelFilter(query.HotelId);
        var logs = db.AuditLogs.AsNoTracking();
        if (hotelId is not null)
            logs = logs.Where(a => a.HotelId == hotelId);
        if (!string.IsNullOrWhiteSpace(query.EntityName))
            logs = logs.Where(a => a.EntityName == query.EntityName);
        if (!string.IsNullOrWhiteSpace(query.EntityId))
            logs = logs.Where(a => a.EntityId == query.EntityId);
        if (!string.IsNullOrWhiteSpace(query.Action))
            logs = logs.Where(a => a.Action == query.Action);

        return await logs.OrderByDescending(a => a.Id).Select(AuditLogDto.Projection).ToPagedResultAsync(query, ct);
    }
}
