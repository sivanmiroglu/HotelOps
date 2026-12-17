using FluentValidation;

namespace HotelOps.Application.Features.RoomTypes;

/// <summary>Create ve Update için ortak kurallar.</summary>
public abstract class RoomTypeFieldsValidator<T> : AbstractValidator<T> where T : IRoomTypeFields
{
    protected RoomTypeFieldsValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20)
            .Matches("^[A-Z0-9_-]+$").WithMessage("Code may contain only uppercase letters, digits, '-' and '_'.");
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.BedInfo).MaximumLength(100);
        RuleFor(x => x.MaxAdults).InclusiveBetween(1, 20);
        RuleFor(x => x.MaxChildren).InclusiveBetween(0, 20);
        RuleFor(x => x.BaseCapacity).GreaterThanOrEqualTo(1)
            .Must((x, capacity) => capacity <= x.MaxAdults + x.MaxChildren)
            .WithMessage("Base capacity cannot exceed max adults + max children.");
        RuleFor(x => x.BasePrice).GreaterThanOrEqualTo(0m).PrecisionScale(18, 2, ignoreTrailingZeros: true);
    }
}

public sealed class CreateRoomTypeRequestValidator : RoomTypeFieldsValidator<CreateRoomTypeRequest>
{
    public CreateRoomTypeRequestValidator()
    {
        RuleFor(x => x.HotelId).GreaterThan(0);
    }
}

public sealed class UpdateRoomTypeRequestValidator : RoomTypeFieldsValidator<UpdateRoomTypeRequest>;
