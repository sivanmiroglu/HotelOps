using HotelOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelOps.Infrastructure.Persistence.Configurations;

public sealed class RatePlanConfiguration : IEntityTypeConfiguration<RatePlan>
{
    public void Configure(EntityTypeBuilder<RatePlan> builder)
    {
        builder.ToTable("RatePlans", t =>
        {
            t.HasCheckConstraint("CK_RatePlans_MinimumStay", "[MinimumStay] >= 1");
            t.HasCheckConstraint("CK_RatePlans_Percents",
                "[LateCancellationFeePercent] BETWEEN 0 AND 1 AND [RequiredDepositPercent] BETWEEN 0 AND 1");
        });
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.CancellationPolicy).HasMaxLength(1000);
        builder.Property(x => x.LateCancellationFeePercent).HasPrecision(5, 4);
        builder.Property(x => x.RequiredDepositPercent).HasPrecision(5, 4);

        builder.HasOne(x => x.Hotel).WithMany().HasForeignKey(x => x.HotelId).OnDelete(DeleteBehavior.Restrict);

        // Doküman Bölüm 16: RatePlan.Code otel bazında unique.
        builder.HasIndex(x => new { x.HotelId, x.Code }).IsUnique();
    }
}

public sealed class RatePlanPriceConfiguration : IEntityTypeConfiguration<RatePlanPrice>
{
    public void Configure(EntityTypeBuilder<RatePlanPrice> builder)
    {
        builder.ToTable("RatePlanPrices", t => t.HasCheckConstraint("CK_RatePlanPrices_Price", "[Price] > 0"));
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasOne(x => x.RatePlan).WithMany().HasForeignKey(x => x.RatePlanId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.RoomType).WithMany().HasForeignKey(x => x.RoomTypeId).OnDelete(DeleteBehavior.Restrict);

        // Doküman 13.10 ve Bölüm 16: (RatePlanId, RoomTypeId, Date) unique. Aynı zamanda fiyat sorgusunun index'i.
        builder.HasIndex(x => new { x.RatePlanId, x.RoomTypeId, x.Date }).IsUnique();
    }
}
