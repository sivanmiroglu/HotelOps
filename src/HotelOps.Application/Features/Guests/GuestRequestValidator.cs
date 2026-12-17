using FluentValidation;

namespace HotelOps.Application.Features.Guests;

/// <summary>Doküman 35.2.</summary>
public sealed class GuestRequestValidator : AbstractValidator<GuestRequest>
{
    public GuestRequestValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(32).Matches(@"^[0-9+()\-\s]*$").WithMessage("Phone may contain digits, spaces, +, -, ( and ).");
        RuleFor(x => x.IdentityType).IsInEnum();
        RuleFor(x => x.IdentityNumber).MaximumLength(32);
        RuleFor(x => x.Nationality).MaximumLength(64);
        RuleFor(x => x.Address).MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.BirthDate)
            .LessThan(_ => DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime))
            .WithMessage("Birth date must be in the past.")
            .When(x => x.BirthDate is not null);
    }
}
