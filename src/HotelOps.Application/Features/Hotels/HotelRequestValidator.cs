using FluentValidation;

namespace HotelOps.Application.Features.Hotels;

public sealed class HotelRequestValidator : AbstractValidator<HotelRequest>
{
    public HotelRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20)
            .Matches("^[A-Z0-9_-]+$").WithMessage("Code may contain only uppercase letters, digits, '-' and '_'.");
        RuleFor(x => x.Address).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3)
            .Matches("^[A-Z]{3}$").WithMessage("Currency must be a 3-letter ISO code such as TRY, EUR or USD.");
        RuleFor(x => x.TaxRate).InclusiveBetween(0m, 1m)
            .WithMessage("Tax rate must be between 0 and 1 (e.g. 0.10 for 10%).");
        RuleFor(x => x.TimeZoneId).NotEmpty()
            .Must(id => TimeZoneInfo.TryFindSystemTimeZoneById(id, out _))
            .WithMessage("Unknown time zone. Use an IANA id such as Europe/Istanbul.");
    }
}
