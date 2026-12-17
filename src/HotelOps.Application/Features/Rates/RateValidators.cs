using FluentValidation;

namespace HotelOps.Application.Features.Rates;

public sealed class RatePlanRequestValidator : AbstractValidator<RatePlanRequest>
{
    public RatePlanRequestValidator()
    {
        RuleFor(x => x.HotelId).GreaterThan(0);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20).Matches("^[A-Z0-9_-]+$")
            .WithMessage("Code may contain only uppercase letters, digits, '-' and '_'.");
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.CancellationPolicy).MaximumLength(1000);
        RuleFor(x => x.FreeCancellationDays).InclusiveBetween(0, 365);
        RuleFor(x => x.LateCancellationFeePercent).InclusiveBetween(0m, 1m);
        RuleFor(x => x.RequiredDepositPercent).InclusiveBetween(0m, 1m);
        RuleFor(x => x.MinimumStay).InclusiveBetween(1, 365);
        RuleFor(x => x.MaximumStay).GreaterThanOrEqualTo(x => x.MinimumStay).When(x => x.MaximumStay is not null)
            .WithMessage("Maximum stay must be greater than or equal to minimum stay.");
    }
}

public sealed class SetPricesRequestValidator : AbstractValidator<SetPricesRequest>
{
    public const int MaxDays = 366;

    public SetPricesRequestValidator()
    {
        RuleFor(x => x.RoomTypeId).GreaterThan(0);
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).WithMessage("'To' must be on or after 'From'.");
        RuleFor(x => x).Must(x => x.To.DayNumber - x.From.DayNumber < MaxDays)
            .WithName("To").WithMessage($"A single update can cover at most {MaxDays} days.");
        RuleFor(x => x.Price).GreaterThan(0m).PrecisionScale(18, 2, ignoreTrailingZeros: true);
    }
}
