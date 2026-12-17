using HotelOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelOps.Infrastructure.Persistence.Configurations;

public sealed class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        builder.ToTable("Rooms");

        builder.Property(x => x.RoomNumber).HasMaxLength(10).IsRequired();
        builder.Property(x => x.Floor).HasMaxLength(10);
        builder.Property(x => x.Notes).HasMaxLength(1000);

        // Status'un setter'ı private; EF Core yine de okuyup yazabilir.
        builder.Property(x => x.Status).IsRequired();

        // SQL Server "rowversion" tipi: her UPDATE'te otomatik artar (Doküman Bölüm 43).
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasOne(x => x.Hotel)
            .WithMany()
            .HasForeignKey(x => x.HotelId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.RoomType)
            .WithMany(t => t.Rooms)
            .HasForeignKey(x => x.RoomTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        // Doküman Bölüm 16, BR-ROOM-001: (HotelId, RoomNumber) unique.
        builder.HasIndex(x => new { x.HotelId, x.RoomNumber }).IsUnique();

        // Doküman Bölüm 17: Room(HotelId, RoomTypeId, Status) index'i (müsaitlik ve Room Rack sorguları için).
        builder.HasIndex(x => new { x.HotelId, x.RoomTypeId, x.Status });

        builder.Ignore(x => x.IsSellable);
    }
}
