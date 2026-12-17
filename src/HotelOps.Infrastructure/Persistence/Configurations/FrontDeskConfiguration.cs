using HotelOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelOps.Infrastructure.Persistence.Configurations;

public sealed class ReservationChargeConfiguration : IEntityTypeConfiguration<ReservationCharge>
{
    public void Configure(EntityTypeBuilder<ReservationCharge> builder)
    {
        builder.ToTable("ReservationCharges", t => t.HasCheckConstraint("CK_ReservationCharges_Amounts", "[Quantity] > 0 AND [UnitPrice] > 0"));
        builder.Property(x => x.Description).HasMaxLength(200).IsRequired();
        builder.HasOne<Reservation>().WithMany(r => r.Charges).HasForeignKey(x => x.ReservationId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments", t =>
        {
            t.HasCheckConstraint("CK_Payments_Amount", "[Amount] > 0");
            t.HasCheckConstraint("CK_Payments_Refunded", "[RefundedAmount] >= 0 AND [RefundedAmount] <= [Amount]");
        });
        builder.Property(x => x.Reference).HasMaxLength(500);
        builder.Property(x => x.GatewayTransactionId).HasMaxLength(100);
        builder.Property(x => x.FailureReason).HasMaxLength(500);
        builder.Ignore(x => x.RefundableAmount);
        builder.HasOne<Reservation>().WithMany(r => r.Payments).HasForeignKey(x => x.ReservationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Payment>().WithMany().HasForeignKey(x => x.OriginalPaymentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.HotelId, x.CreatedAt });
    }
}

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices");
        builder.Property(x => x.InvoiceNumber).HasMaxLength(20).IsRequired();
        builder.Property(x => x.GuestName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        builder.HasIndex(x => x.InvoiceNumber).IsUnique();
        builder.HasIndex(x => x.ReservationId).IsUnique(); // rezervasyon başına tek fatura
        builder.HasOne(x => x.Reservation).WithMany().HasForeignKey(x => x.ReservationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> builder)
    {
        builder.ToTable("InvoiceLines");
        builder.Property(x => x.Description).HasMaxLength(300).IsRequired();
    }
}

public sealed class HousekeepingTaskConfiguration : IEntityTypeConfiguration<HousekeepingTask>
{
    public void Configure(EntityTypeBuilder<HousekeepingTask> builder)
    {
        builder.ToTable("HousekeepingTasks", t => t.HasCheckConstraint("CK_HousekeepingTasks_Priority", "[Priority] BETWEEN 1 AND 3"));
        builder.Property(x => x.AssignedToUserId).HasMaxLength(450);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.HasOne(x => x.Room).WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Reservation>().WithMany().HasForeignKey(x => x.ReservationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.HotelId, x.Status, x.ScheduledDate });
        builder.HasIndex(x => x.AssignedToUserId);
    }
}

public sealed class MaintenanceTicketConfiguration : IEntityTypeConfiguration<MaintenanceTicket>
{
    public void Configure(EntityTypeBuilder<MaintenanceTicket> builder)
    {
        builder.ToTable("MaintenanceTickets", t => t.HasCheckConstraint("CK_MaintenanceTickets_Priority", "[Priority] BETWEEN 1 AND 3"));
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.ResolutionNotes).HasMaxLength(2000);
        builder.Property(x => x.AssignedToUserId).HasMaxLength(450);
        builder.HasOne(x => x.Room).WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.HotelId, x.Status });
    }
}
