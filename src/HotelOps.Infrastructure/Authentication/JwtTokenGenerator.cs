using System.Globalization;
using System.Security.Claims;
using System.Text;
using HotelOps.Application.Common.Security;
using HotelOps.Infrastructure.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace HotelOps.Infrastructure.Authentication;

public interface IJwtTokenGenerator
{
    (string Token, DateTime ExpiresAt) Generate(ApplicationUser user, IEnumerable<string> roles);
}

/// <summary>
/// Access token üretir. Token içindeki claim'ler (Doküman 36.1): sub, email, role, hotelId.
/// </summary>
public sealed class JwtTokenGenerator(IOptions<JwtOptions> options, TimeProvider timeProvider) : IJwtTokenGenerator
{
    private readonly JwtOptions _options = options.Value;

    public (string Token, DateTime ExpiresAt) Generate(ApplicationUser user, IEnumerable<string> roles)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var expiresAt = now.AddMinutes(_options.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(HotelOpsClaimTypes.FullName, user.FullName),
        };

        if (user.HotelId is not null)
            claims.Add(new Claim(HotelOpsClaimTypes.HotelId, user.HotelId.Value.ToString(CultureInfo.InvariantCulture)));

        claims.AddRange(roles.Select(role => new Claim("role", role)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now,
            NotBefore = now,
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        };

        var token = new JsonWebTokenHandler().CreateToken(descriptor);
        return (token, expiresAt);
    }
}
