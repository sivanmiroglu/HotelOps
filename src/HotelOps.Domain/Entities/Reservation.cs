using HotelOps.Domain.Common;
using HotelOps.Domain.Enums;
using HotelOps.Domain.Exceptions;
using HotelOps.Domain.Pricing;
using HotelOps.Domain.Rules;

namespace HotelOps.Domain.Entities;

/// <summary>
/// Rezervasyon. Fiyatlar oluşturulduğu andaki değerlerle SNAPSHOT olarak saklanır (ReservationNight):
/// fiyat planı sonradan değişse bile rezervasyonun tutarı değişmez.
/// </summary>
public class Reservation : AuditableEntity, IHotelScoped
{
    public string ReservationNumber { get; set; } = null!;

    public long HotelId { get; set; }
    public Hotel Hotel { get; set; } = null!;

    /// <summary>Rezervasyon sahibi (ana misafir).</summary>
    public long GuestId { get; set; }
    public Guest Guest { get; set; } = null!;

    public long RoomTypeId { get; set; }
    public RoomType RoomType { get; set; } = null!;

    public long RatePlanId { get; set; }
    public RatePlan RatePlan { get; set; } = null!;

    /// <summary>Oda ataması opsiyonel: rezervasyon oda TİPİNE yapılır, oda check-in'e kadar atanabilir.</summary>
    public long? RoomId { get; set; }
    public Room? Room { get; set; }

    public DateOnly CheckInDate { get; set; }
    public DateOnly CheckOutDate { get; set; }
    public int Adults { get; set; } = 1;
    public int Children { get; set; }

    public ReservationStatus Status { get; private set; } = ReservationStatus.Pending;

    public string CurrencyCode { get; set; } = "TRY";
    public decimal SubTotal { get; private set; }
    public decimal DiscountTotal { get; private set; }
    public decimal TaxTotal { get; private set; }
    public decimal GrandTotal { get; private set; }
    public decimal RequiredDeposit { get; set; }
    public decimal CancellationFee { get; private set; }

    public string? SpecialRequests { get; set; }
    public string? CancellationReason { get; private set; }
    public DateTime? ConfirmedAt { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public DateTime? CheckedInAt { get; private set; }
    public DateTime? CheckedOutAt { get; private set; }

    public byte[] RowVersion { get; set; } = [];

    public List<ReservationNight> Nights { get; } = [];
    public List<ReservationGuest> Guests { get; } = [];
    public List<ReservationCharge> Charges { get; } = [];
    public List<Payment> Payments { get; } = [];

    public int NightCount => CheckOutDate.DayNumber - CheckInDate.DayNumber;

    /// <summary>Hesaplanan fiyat kırılımını rezervasyona yazar (snapshot).</summary>
    public void ApplyPrice(PriceBreakdown price)
    {
        Nights.Clear();
        Nights.AddRange(price.Nights.Select(n => new ReservationNight
        {
            StayDate = n.StayDate, BaseRate = n.BaseRate, DiscountAmount = n.DiscountAmount, TaxAmount = n.TaxAmount, NetAmount = n.NetAmount
        }));
        SubTotal = price.SubTotal;
        DiscountTotal = price.DiscountTotal;
        TaxTotal = price.TaxTotal;
        GrandTotal = price.GrandTotal;
    }

    public void Confirm(DateTime utcNow)
    {
        MoveTo(ReservationStatus.Confirmed);
        ConfirmedAt = utcNow;
    }

    public void Cancel(string reason, decimal fee, DateTime utcNow)
    {
        MoveTo(ReservationStatus.Cancelled);
        CancellationReason = reason;
        CancellationFee = fee;
        CancelledAt = utcNow;
        RoomId = null; // oda serbest kalır
    }

    public void MarkNoShow(decimal fee, DateTime utcNow)
    {
        MoveTo(ReservationStatus.NoShow);
        CancellationFee = fee;
        CancelledAt = utcNow;
        RoomId = null;
    }

    public void CheckIn(DateTime utcNow)
    {
        if (RoomId is null)
            throw new DomainException("A room must be assigned before check-in.");
        MoveTo(ReservationStatus.CheckedIn);
        CheckedInAt = utcNow;
    }

    public void CheckOut(DateTime utcNow)
    {
        MoveTo(ReservationStatus.CheckedOut);
        CheckedOutAt = utcNow;
    }

    /// <summary>[CheckIn, CheckOut) aralığı başka bir aralıkla çakışıyor mu? Çıkış günü yeni girişe uygundur.</summary>
    public static bool Overlaps(DateOnly aIn, DateOnly aOut, DateOnly bIn, DateOnly bOut) => aIn < bOut && bIn < aOut;

    private void MoveTo(ReservationStatus target)
    {
        if (!ReservationStatusTransitions.IsAllowed(Status, target))
            throw new InvalidStateTransitionException(nameof(Reservation), Status, target);
        Status = target;
    }
}

/// <summary>Gecelik fiyat snapshot'ı (Doküman 13.12).</summary>
public class ReservationNight : BaseEntity
{
    public long ReservationId { get; set; }
    public DateOnly StayDate { get; set; }
    public decimal BaseRate { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal NetAmount { get; set; }
}

/// <summary>Rezervasyondaki ek misafirler (refakatçiler). Ana misafir Reservation.GuestId'dedir.</summary>
public class ReservationGuest : BaseEntity
{
    public long ReservationId { get; set; }
    public long GuestId { get; set; }
    public Guest Guest { get; set; } = null!;
}
