using HotelOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelOps.Infrastructure.Persistence.Configurations;

public sealed class GuestConfiguration : IEntityTypeConfiguration<Guest>
{
    public void Configure(EntityTypeBuilder<Guest> builder)
    {
        builder.ToTable("Guests");
        builder.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.LastName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(256);
        builder.Property(x => x.Phone).HasMaxLength(32);
        builder.Property(x => x.IdentityNumber).HasMaxLength(32);
        builder.Property(x => x.Nationality).HasMaxLength(64);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Ignore(x => x.FullName);
        builder.Ignore(x => x.HasCompleteIdentity);

        // Doküman Bölüm 17: Guest(Email), Guest(Phone). Ad-soyad araması için de index.
        builder.HasIndex(x => x.Email);
        builder.HasIndex(x => x.Phone);
        builder.HasIndex(x => new { x.LastName, x.FirstName });
    }
}
