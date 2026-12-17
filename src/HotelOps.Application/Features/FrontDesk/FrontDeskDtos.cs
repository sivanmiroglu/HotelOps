using FluentValidation;
using HotelOps.Application.Features.Reservations;
using HotelOps.Domain.Enums;

namespace HotelOps.Application.Features.FrontDesk;

public sealed record CheckInRequest(long? RoomId = null);
public sealed record AddChargeRequest(ChargeCategory Category, string Description, int Quantity, decimal UnitPrice);
public sealed record PaymentRequest(decimal Amount, PaymentMethod Method, string? Reference = null);
public sealed record RefundRequest(decimal Amount, string Reason);

public sealed record ChargeDto(long Id, ChargeCategory Category, string Description, int Quantity, decimal UnitPrice,
    decimal NetAmount, decimal TaxAmount, decimal TotalAmount, DateTime CreatedAt);

public sealed record PaymentDto(long Id, PaymentType Type, PaymentMethod Method, PaymentStatus Status, decimal Amount,
    decimal RefundedAmount, decimal RefundableAmount, long? OriginalPaymentId, string? Reference, string? FailureReason, DateTime CreatedAt);

public sealed record FolioDto(long ReservationId, string ReservationNumber, ReservationStatus Status, string CurrencyCode,
    decimal RoomTotal, decimal ChargesTotal, decimal AmountDue, decimal Paid, decimal Balance, decimal RequiredDeposit,
    IReadOnlyList<ChargeDto> Charges, IReadOnlyList<PaymentDto> Payments, long? InvoiceId);

public sealed record InvoiceLineDto(string Description, int Quantity, decimal UnitPrice, decimal DiscountAmount, decimal TaxAmount, decimal TotalAmount);

public sealed record InvoiceDto(long Id, string InvoiceNumber, long ReservationId, string ReservationNumber, string HotelName,
    string GuestName, string CurrencyCode, DateTime IssuedAt, decimal SubTotal, decimal DiscountTotal, decimal TaxTotal,
    decimal GrandTotal, decimal PaidAmount, IReadOnlyList<InvoiceLineDto> Lines);

public sealed record FrontDeskSummaryDto(long HotelId, DateOnly Today,
    IReadOnlyList<ReservationListItemDto> Arrivals, IReadOnlyList<ReservationListItemDto> Departures, IReadOnlyList<ReservationListItemDto> InHouse);

public sealed record RoomRackItemDto(long RoomId, string RoomNumber, string? Floor, string RoomTypeName, RoomStatus Status, bool IsActive,
    long? CurrentReservationId, string? CurrentGuest, DateOnly? CurrentCheckOut,
    long? ArrivalReservationId, string? ArrivalGuest);

public sealed class AddChargeRequestValidator : AbstractValidator<AddChargeRequest>
{
    public AddChargeRequestValidator()
    {
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Quantity).InclusiveBetween(1, 100);
        RuleFor(x => x.UnitPrice).GreaterThan(0).LessThanOrEqualTo(1_000_000);
    }
}

public sealed class PaymentRequestValidator : AbstractValidator<PaymentRequest>
{
    public PaymentRequestValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.Method).IsInEnum();
        RuleFor(x => x.Reference).MaximumLength(100);
    }
}

public sealed class RefundRequestValidator : AbstractValidator<RefundRequest>
{
    public RefundRequestValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
