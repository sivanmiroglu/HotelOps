using FluentValidation;

namespace HotelOps.Application.Features.Rooms;

internal static class RoomRules
{
    public static IRuleBuilderOptions<T, string> ValidRoomNumber<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(10)
            .Matches("^[A-Za-z0-9-]+$").WithMessage("Room number may contain only letters, digits and '-'.");

    public static bool BeBase64(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return false;
        Span<byte> buffer = stackalloc byte[64];
        return Convert.TryFromBase64String(value, buffer, out _);
    }
}

public sealed class CreateRoomRequestValidator : AbstractValidator<CreateRoomRequest>
{
    public CreateRoomRequestValidator()
    {
        RuleFor(x => x.HotelId).GreaterThan(0);
        RuleFor(x => x.RoomTypeId).GreaterThan(0);
        RuleFor(x => x.RoomNumber).ValidRoomNumber();
        RuleFor(x => x.Floor).MaximumLength(10);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class UpdateRoomRequestValidator : AbstractValidator<UpdateRoomRequest>
{
    public UpdateRoomRequestValidator()
    {
        RuleFor(x => x.RoomTypeId).GreaterThan(0);
        RuleFor(x => x.RoomNumber).ValidRoomNumber();
        RuleFor(x => x.Floor).MaximumLength(10);
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.RowVersion).Must(RoomRules.BeBase64)
            .WithMessage("RowVersion is required. Send the value you received when reading the room.");
    }
}

public sealed class ChangeRoomStatusRequestValidator : AbstractValidator<ChangeRoomStatusRequest>
{
    public ChangeRoomStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.RowVersion).Must(RoomRules.BeBase64).When(x => x.RowVersion is not null)
            .WithMessage("RowVersion must be a base64 value.");
    }
}
