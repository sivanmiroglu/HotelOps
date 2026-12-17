using HotelOps.Application.Common.Interfaces;
using HotelOps.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HotelOps.Infrastructure.Persistence.Interceptors;

/// <summary>
/// SaveChanges'tan hemen önce çalışır ve
///  - yeni kayıtlara CreatedAt / CreatedByUserId,
///  - değişen kayıtlara UpdatedAt / UpdatedByUserId yazar,
///  - ISoftDeletable kayıtlar silinmek istenirse fiziksel silme yerine IsDeleted = true yapar.
/// Böylece bu işleri hiçbir serviste elle yapmamız gerekmez.
/// Tarih için DateTime.UtcNow yerine TimeProvider kullanıyoruz: testlerde zamanı sabitleyebilmek için.
/// </summary>
public sealed class AuditableEntityInterceptor(ICurrentUser currentUser, TimeProvider timeProvider)
    : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
            UpdateEntities(eventData.Context);

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
            UpdateEntities(eventData.Context);

        return base.SavingChanges(eventData, result);
    }

    private void UpdateEntities(DbContext context)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var userId = currentUser.UserId;

        foreach (var entry in context.ChangeTracker.Entries<IAuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.CreatedByUserId ??= userId;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
                entry.Entity.UpdatedByUserId = userId;
            }
        }

        foreach (var entry in context.ChangeTracker.Entries<ISoftDeletable>())
        {
            if (entry.State != EntityState.Deleted)
                continue;

            entry.State = EntityState.Modified;
            entry.Entity.IsDeleted = true;
            entry.Entity.DeletedAt = now;
        }
    }
}
