using HotelOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace HotelOps.Application.Common.Interfaces;

/// <summary>
/// Application katmanının veritabanını gördüğü pencere.
/// Gerçek implementasyon (AppDbContext) Infrastructure'dadır; Application SQL Server'ı bilmez.
/// Ayrı bir Repository katmanı yazmıyoruz: DbSet zaten bir repository, DbContext zaten bir Unit of Work.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<Hotel> Hotels { get; }
    DbSet<RoomType> RoomTypes { get; }
    DbSet<Room> Rooms { get; }
    DbSet<Guest> Guests { get; }
    DbSet<RatePlan> RatePlans { get; }
    DbSet<RatePlanPrice> RatePlanPrices { get; }
    DbSet<Reservation> Reservations { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<ReservationCharge> ReservationCharges { get; }
    DbSet<Payment> Payments { get; }
    DbSet<Invoice> Invoices { get; }
    DbSet<HousekeepingTask> HousekeepingTasks { get; }
    DbSet<MaintenanceTicket> MaintenanceTickets { get; }

    /// <summary>
    /// Bir entity'nin EF Core takip bilgisine erişim. Concurrency kontrolünde
    /// istemciden gelen RowVersion'ı "orijinal değer" olarak ayarlamak için kullanıyoruz.
    /// (DbContext.Entry metodu bu imzayı zaten karşılar.)
    /// </summary>
    EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
