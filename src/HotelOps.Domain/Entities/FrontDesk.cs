using HotelOps.Domain.Common;
using HotelOps.Domain.Enums;

namespace HotelOps.Domain.Entities;

/// <summary>Konaklama sırasında folio'ya eklenen ek harcama (minibar, restoran...).</summary>
public class ReservationCharge : AuditableEntity
{
    public long ReservationId { get; set; }
    public ChargeCategory Category { get; set; }
    public string Description { get; set; } = null!;
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    /// <summary>Vergi hariç tutar = Quantity × UnitPrice.</summary>
    public decimal NetAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
}

public class Payment : AuditableEntity
{
    public long ReservationId { get; set; }
    public long HotelId { get; set; }
    public PaymentType Type { get; set; } = PaymentType.Payment;
    public PaymentMethod Method { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public decimal Amount { get; set; }
    /// <summary>Bu tahsilattan şimdiye kadar iade edilen tutar.</summary>
    public decimal RefundedAmount { get; set; }
    /// <summary>İade kaydı ise hangi tahsilatın iadesi.</summary>
    public long? OriginalPaymentId { get; set; }
    public string? Reference { get; set; }
    public string? GatewayTransactionId { get; set; }
    public string? FailureReason { get; set; }
    public DateTime? ProcessedAt { get; set; }

    public decimal RefundableAmount => Type == PaymentType.Payment && Status is PaymentStatus.Completed or PaymentStatus.PartiallyRefunded
        ? Amount - RefundedAmount : 0m;
}

public class Invoice : AuditableEntity, IHotelScoped
{
    public string InvoiceNumber { get; set; } = null!;
    public long HotelId { get; set; }
    public long ReservationId { get; set; }
    public Reservation Reservation { get; set; } = null!;
    public string GuestName { get; set; } = null!;
    public string CurrencyCode { get; set; } = "TRY";
    public DateTime IssuedAt { get; set; }
    public decimal SubTotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal PaidAmount { get; set; }
    public List<InvoiceLine> Lines { get; } = [];
}

public class InvoiceLine : BaseEntity
{
    public long InvoiceId { get; set; }
    public string Description { get; set; } = null!;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
}

public class HousekeepingTask : AuditableEntity, IHotelScoped
{
    public long HotelId { get; set; }
    public long RoomId { get; set; }
    public Room Room { get; set; } = null!;
    public long? ReservationId { get; set; }
    public HousekeepingTaskType Type { get; set; }
    public HousekeepingStatus Status { get; set; } = HousekeepingStatus.Pending;
    public int Priority { get; set; } = 2; // 1 yüksek, 2 normal, 3 düşük
    public string? AssignedToUserId { get; set; }
    public string? Notes { get; set; }
    public DateOnly ScheduledDate { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

/// <summary>
/// Folio (hesap özeti) hesabı:
///   Borç   = İptal/No-show ise iptal ücreti; değilse konaklama toplamı + ek harcamalar
///   Ödenen = Tamamlanan tahsilatlar − tamamlanan iadeler
///   Bakiye = Borç − Ödenen   (check-out için 0 olmalı)
/// </summary>
public static class Folio
{
    public sealed record Summary(decimal RoomTotal, decimal ChargesTotal, decimal AmountDue, decimal Paid, decimal Balance);

    public static Summary Calculate(Reservation r, IEnumerable<ReservationCharge> charges, IEnumerable<Payment> payments)
    {
        var chargesTotal = charges.Sum(c => c.TotalAmount);
        var due = r.Status is ReservationStatus.Cancelled or ReservationStatus.NoShow ? r.CancellationFee : r.GrandTotal + chargesTotal;
        var completed = payments.Where(p => p.Status is PaymentStatus.Completed or PaymentStatus.Refunded or PaymentStatus.PartiallyRefunded).ToList();
        var paid = completed.Where(p => p.Type == PaymentType.Payment).Sum(p => p.Amount)
                   - completed.Where(p => p.Type == PaymentType.Refund).Sum(p => p.Amount);
        return new Summary(r.GrandTotal, chargesTotal, due, paid, due - paid);
    }
}
