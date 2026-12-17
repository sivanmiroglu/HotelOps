using HotelOps.Application.Features.Guests;
using HotelOps.Domain.Entities;
using HotelOps.Domain.Enums;
using Microsoft.Extensions.Time.Testing;

namespace HotelOps.UnitTests.Pricing;

public sealed class GuestRulesTests
{
    [Theory]
    [InlineData("12345678901", "*******8901")]
    [InlineData("AB12", "****")]
    [InlineData(null, null)]
    public void Identity_number_is_masked(string? value, string? expected)
    {
        SensitiveData.Mask(value).Should().Be(expected);
    }

    [Fact]
    public void Guest_without_identity_is_not_ready_for_check_in()
    {
        new Guest { FirstName = "A", LastName = "B" }.HasCompleteIdentity.Should().BeFalse();
        new Guest { FirstName = "A", LastName = "B", IdentityType = IdentityType.Passport, IdentityNumber = "X1" }.HasCompleteIdentity.Should().BeTrue();
    }

    [Fact]
    public void Validator_requires_names_and_valid_email_and_past_birth_date()
    {
        var validator = new GuestRequestValidator(new FakeTimeProvider(new DateTimeOffset(2026, 10, 10, 0, 0, 0, TimeSpan.Zero)));

        var result = validator.Validate(new GuestRequest("", "", "not-mail", null, null, null, null, new DateOnly(2030, 1, 1), null, null));

        result.Errors.Select(e => e.PropertyName).Should().Contain(["FirstName", "LastName", "Email", "BirthDate"]);
    }
}
