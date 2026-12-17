using System.Linq.Expressions;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Domain.Common;
using HotelOps.Domain.Entities;
using HotelOps.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HotelOps.Infrastructure.Persistence;

/// <summary>
/// Uygulamanın tek DbContext'i. IdentityDbContext'ten türediği için AspNetUsers, AspNetRoles vb.
/// Identity tabloları da bu context ile yönetilir.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser>(options), IApplicationDbContext
{
    public DbSet<Hotel> Hotels => Set<Hotel>();
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Guest> Guests => Set<Guest>();
    public DbSet<RatePlan> RatePlans => Set<RatePlan>();
    public DbSet<RatePlanPrice> RatePlanPrices => Set<RatePlanPrice>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ReservationCharge> ReservationCharges => Set<ReservationCharge>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<HousekeepingTask> HousekeepingTasks => Set<HousekeepingTask>();
    public DbSet<MaintenanceTicket> MaintenanceTickets => Set<MaintenanceTicket>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Persistence/Configurations klasöründeki tüm IEntityTypeConfiguration<T> sınıflarını uygular (Doküman Bölüm 41).
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        builder.HasSequence<long>(DocumentNumberGenerator.ReservationSequence).StartsAt(1);
        builder.HasSequence<long>(DocumentNumberGenerator.InvoiceSequence).StartsAt(1);

        ApplySoftDeleteFilters(builder);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Tüm decimal alanlar varsayılan olarak decimal(18,2) olsun (Doküman Bölüm 16).
        // Farklı hassasiyet gereken alanlar (örn. vergi oranı) kendi configuration'ında ezilir.
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);

        // Enum'ları veritabanında sayı yerine okunabilir metin olarak saklıyoruz: "Confirmed", "Dirty"...
        // SQL'de rapor yazarken ve DBeaver'da tabloya bakarken çok daha anlaşılır.
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(32);
    }

    /// <summary>
    /// ISoftDeletable olan her entity'ye "WHERE IsDeleted = 0" filtresi ekler.
    /// Silinmiş kayıtları görmek gerekirse sorguda IgnoreQueryFilters() kullanılır.
    /// </summary>
    private static void ApplySoftDeleteFilters(ModelBuilder builder)
    {
        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            if (!typeof(ISoftDeletable).IsAssignableFrom(entityType.ClrType))
                continue;

            var parameter = Expression.Parameter(entityType.ClrType, "e");
            var body = Expression.Equal(
                Expression.Property(parameter, nameof(ISoftDeletable.IsDeleted)),
                Expression.Constant(false));

            builder.Entity(entityType.ClrType).HasQueryFilter(Expression.Lambda(body, parameter));
        }
    }
}
