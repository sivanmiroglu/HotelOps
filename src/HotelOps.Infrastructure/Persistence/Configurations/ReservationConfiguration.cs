using HotelOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelOps.Infrastructure.Persistence.Configurations;

public sealed class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        builder.ToTable("Reservations", t =>
        {
            t.HasCheckConstraint("CK_Reservations_Dates", "[CheckOutDate] > [CheckInDate]");
            t.HasCheckConstraint("CK_Reservations_Guests", "[Adults] >= 1 AND [Children] >= 0");
            t.HasCheckConstraint("CK_Reservations_Amounts", "[GrandTotal] >= 0 AND [DiscountTotal] >= 0 AND [CancellationFee] >= 0");
        });
        builder.Property(x => x.ReservationNumber).HasMaxLength(20).IsRequired();
        builder.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        builder.Property(x => x.SpecialRequests).HasMaxLength(1000);
        builder.Property(x => x.CancellationReason).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Ignore(x => x.NightCount);

        builder.HasOne(x => x.Hotel).WithMany().HasForeignKey(x => x.HotelId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Guest).WithMany().HasForeignKey(x => x.GuestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.RoomType).WithMany().HasForeignKey(x => x.RoomTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.RatePlan).WithMany().HasForeignKey(x => x.RatePlanId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Room).WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Nights).WithOne().HasForeignKey(x => x.ReservationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Guests).WithOne().HasForeignKey(x => x.ReservationId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.ReservationNumber).IsUnique();
        // Müsaitlik sorgusunun index'i (Doküman Bölüm 16): otel + tip + tarih aralığı + durum.
        builder.HasIndex(x => new { x.HotelId, x.RoomTypeId, x.CheckInDate, x.CheckOutDate, x.Status });
        builder.HasIndex(x => new { x.RoomId, x.CheckInDate, x.CheckOutDate });
        builder.HasIndex(x => x.GuestId);
    }
}

public sealed class ReservationNightConfiguration : IEntityTypeConfiguration<ReservationNight>
{
    public void Configure(EntityTypeBuilder<ReservationNight> builder)
    {
        builder.ToTable("ReservationNights");
        builder.HasIndex(x => new { x.ReservationId, x.StayDate }).IsUnique();
    }
}

public sealed class ReservationGuestConfiguration : IEntityTypeConfiguration<ReservationGuest>
{
    public void Configure(EntityTypeBuilder<ReservationGuest> builder)
    {
        builder.ToTable("ReservationGuests");
        builder.HasOne(x => x.Guest).WithMany().HasForeignKey(x => x.GuestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ReservationId, x.GuestId }).IsUnique();
    }
}

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.Property(x => x.UserId).HasMaxLength(450);
        builder.Property(x => x.UserEmail).HasMaxLength(256);
        builder.Property(x => x.Action).HasMaxLength(50).IsRequired();
        builder.Property(x => x.EntityName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityId).HasMaxLength(50).IsRequired();
        builder.HasIndex(x => new { x.EntityName, x.EntityId });
        builder.HasIndex(x => new { x.HotelId, x.CreatedAt });
    }
}
