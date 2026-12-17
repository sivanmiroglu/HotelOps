using FluentValidation;

namespace HotelOps.Application.Features.Reservations;

public sealed class CreateReservationRequestValidator : AbstractValidator<CreateReservationRequest>
{
    public CreateReservationRequestValidator()
    {
        RuleFor(x => x.GuestId).GreaterThan(0);
        RuleFor(x => x.RoomTypeId).GreaterThan(0);
        RuleFor(x => x.RatePlanId).GreaterThan(0);
        RuleFor(x => x.CheckOutDate).GreaterThan(x => x.CheckInDate).WithMessage("Check-out date must be after check-in date.");
        RuleFor(x => x.Adults).InclusiveBetween(1, 20);
        RuleFor(x => x.Children).InclusiveBetween(0, 20);
        RuleFor(x => x.Discount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SpecialRequests).MaximumLength(1000);
        RuleFor(x => x.AdditionalGuestIds).Must(ids => ids is null || ids.Count <= 20);
    }
}

public sealed class UpdateReservationRequestValidator : AbstractValidator<UpdateReservationRequest>
{
    public UpdateReservationRequestValidator()
    {
        RuleFor(x => x.RoomTypeId).GreaterThan(0);
        RuleFor(x => x.RatePlanId).GreaterThan(0);
        RuleFor(x => x.CheckOutDate).GreaterThan(x => x.CheckInDate).WithMessage("Check-out date must be after check-in date.");
        RuleFor(x => x.Adults).InclusiveBetween(1, 20);
        RuleFor(x => x.Children).InclusiveBetween(0, 20);
        RuleFor(x => x.Discount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SpecialRequests).MaximumLength(1000);
    }
}

public sealed class CancelReservationRequestValidator : AbstractValidator<CancelReservationRequest>
{
    public CancelReservationRequestValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
}

public sealed class AvailabilityQueryValidator : AbstractValidator<AvailabilityQuery>
{
    public AvailabilityQueryValidator()
    {
        RuleFor(x => x.CheckOut).GreaterThan(x => x.CheckIn).WithMessage("Check-out date must be after check-in date.");
        RuleFor(x => x).Must(x => x.CheckOut.DayNumber - x.CheckIn.DayNumber <= 60).WithName("CheckOut").WithMessage("A stay cannot be longer than 60 nights.");
        RuleFor(x => x.Adults).InclusiveBetween(1, 20);
        RuleFor(x => x.Children).InclusiveBetween(0, 20);
    }
}
