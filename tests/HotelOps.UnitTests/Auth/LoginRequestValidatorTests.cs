using HotelOps.Application.Features.Auth;

namespace HotelOps.UnitTests.Auth;

public sealed class LoginRequestValidatorTests
{
    private readonly LoginRequestValidator _validator = new();

    [Fact]
    public void Valid_request_passes()
    {
        _validator.Validate(new LoginRequest("reception@hotelops.local", "Password123!")).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("", "Password123!", "Email")]
    [InlineData("not-an-email", "Password123!", "Email")]
    [InlineData("reception@hotelops.local", "", "Password")]
    public void Invalid_request_fails_on_expected_field(string email, string password, string expectedField)
    {
        var result = _validator.Validate(new LoginRequest(email, password));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == expectedField);
    }
}
