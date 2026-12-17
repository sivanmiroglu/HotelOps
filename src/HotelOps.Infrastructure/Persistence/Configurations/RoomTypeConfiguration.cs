using HotelOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelOps.Infrastructure.Persistence.Configurations;

public sealed class RoomTypeConfiguration : IEntityTypeConfiguration<RoomType>
{
    public void Configure(EntityTypeBuilder<RoomType> builder)
    {
        builder.ToTable("RoomTypes", t =>
        {
            // Veritabanı seviyesinde de güvence: uygulama hatası olsa bile anlamsız veri yazılamaz.
            t.HasCheckConstraint("CK_RoomTypes_MaxAdults", "[MaxAdults] >= 1");
            t.HasCheckConstraint("CK_RoomTypes_MaxChildren", "[MaxChildren] >= 0");
            t.HasCheckConstraint("CK_RoomTypes_BasePrice", "[BasePrice] >= 0");
        });

        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.BedInfo).HasMaxLength(100);

        builder.HasOne(x => x.Hotel)
            .WithMany()
            .HasForeignKey(x => x.HotelId)
            .OnDelete(DeleteBehavior.Restrict);

        // Aynı otelde aynı oda tipi kodu iki kez olamaz.
        builder.HasIndex(x => new { x.HotelId, x.Code }).IsUnique();
    }
}
