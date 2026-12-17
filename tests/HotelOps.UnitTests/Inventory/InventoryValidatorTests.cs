using HotelOps.Application.Features.Hotels;
using HotelOps.Application.Features.RoomTypes;

namespace HotelOps.UnitTests.Inventory;

public sealed class InventoryValidatorTests
{
    private static CreateRoomTypeRequest ValidRoomType() =>
        new(1, "Deluxe", "DLX", null, BaseCapacity: 2, MaxAdults: 3, MaxChildren: 1, "1 King", 4250m);

    [Fact]
    public void Valid_room_type_passes()
    {
        new CreateRoomTypeRequestValidator().Validate(ValidRoomType()).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Base_capacity_cannot_exceed_total_capacity()
    {
        var result = new CreateRoomTypeRequestValidator().Validate(ValidRoomType() with { BaseCapacity = 5 });

        result.Errors.Should().Contain(e => e.PropertyName == "BaseCapacity");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(10.123)]
    public void Base_price_must_be_non_negative_money(decimal price)
    {
        var result = new CreateRoomTypeRequestValidator().Validate(ValidRoomType() with { BasePrice = price });

        result.Errors.Should().Contain(e => e.PropertyName == "BasePrice");
    }

    [Theory]
    [InlineData("dlx")]
    [InlineData("DLX 1")]
    public void Room_type_code_must_be_uppercase_without_spaces(string code)
    {
        new CreateRoomTypeRequestValidator().Validate(ValidRoomType() with { Code = code }).IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData(1.5)]
    [InlineData(-0.1)]
    public void Hotel_tax_rate_must_be_between_0_and_1(decimal taxRate)
    {
        var request = new HotelRequest("H", "H1", "A", "P", "h@h.com", new TimeOnly(14, 0), new TimeOnly(12, 0), "TRY", taxRate, "Europe/Istanbul");

        new HotelRequestValidator().Validate(request).Errors.Should().Contain(e => e.PropertyName == "TaxRate");
    }
}
