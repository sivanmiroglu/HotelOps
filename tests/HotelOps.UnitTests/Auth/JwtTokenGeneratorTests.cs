using HotelOps.Infrastructure.Authentication;
using HotelOps.Infrastructure.Identity;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;

namespace HotelOps.UnitTests.Auth;

public sealed class JwtTokenGeneratorTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);

    private static JwtTokenGenerator CreateSut() => new(
        Options.Create(new JwtOptions
        {
            Issuer = "HotelOps",
            Audience = "HotelOps.Clients",
            SigningKey = "unit-test-signing-key-that-is-long-enough-1234567890",
            AccessTokenMinutes = 60,
        }),
        new FakeTimeProvider(Now));

    private static ApplicationUser CreateUser(long? hotelId) => new()
    {
        Id = "user-1",
        Email = "reception@hotelops.local",
        FirstName = "Ayse",
        LastName = "Kaya",
        HotelId = hotelId,
    };

    [Fact]
    public void Generate_includes_sub_email_role_and_hotelId_claims()
    {
        var (token, _) = CreateSut().Generate(CreateUser(hotelId: 1), ["Receptionist"]);

        var jwt = new JsonWebToken(token);
        jwt.Subject.Should().Be("user-1");
        jwt.GetClaim("email").Value.Should().Be("reception@hotelops.local");
        jwt.GetClaim("role").Value.Should().Be("Receptionist");
        jwt.GetClaim("hotelId").Value.Should().Be("1");
        jwt.Issuer.Should().Be("HotelOps");
        jwt.Audiences.Should().ContainSingle().Which.Should().Be("HotelOps.Clients");
    }

    [Fact]
    public void Generate_sets_expiry_from_options()
    {
        var (token, expiresAt) = CreateSut().Generate(CreateUser(hotelId: 1), []);

        expiresAt.Should().Be(Now.UtcDateTime.AddMinutes(60));
        new JsonWebToken(token).ValidTo.Should().Be(expiresAt);
    }

    [Fact]
    public void Generate_omits_hotelId_claim_for_users_without_hotel()
    {
        var (token, _) = CreateSut().Generate(CreateUser(hotelId: null), ["Admin"]);

        new JsonWebToken(token).TryGetClaim("hotelId", out _).Should().BeFalse();
    }

    [Fact]
    public void Generate_adds_one_role_claim_per_role()
    {
        var (token, _) = CreateSut().Generate(CreateUser(hotelId: 1), ["Admin", "HotelManager"]);

        new JsonWebToken(token).Claims.Where(c => c.Type == "role").Select(c => c.Value)
            .Should().BeEquivalentTo(["Admin", "HotelManager"]);
    }
}
