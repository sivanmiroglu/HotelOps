using System.Globalization;
using System.Security.Claims;
using HotelOps.Application.Common.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace HotelOps.Infrastructure.Identity;

/// <summary>
/// MVC'de kullanıcı giriş yaptığında cookie içine yazılacak claim'leri üretir.
/// Varsayılan claim'lere (id, email, roller) hotelId ve fullName ekliyoruz;
/// böylece MVC'de de API'deki JWT ile aynı bilgilere sahip oluyoruz.
/// </summary>
public sealed class AppUserClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        identity.AddClaim(new Claim(HotelOpsClaimTypes.FullName, user.FullName));
        if (user.HotelId is not null)
            identity.AddClaim(new Claim(HotelOpsClaimTypes.HotelId, user.HotelId.Value.ToString(CultureInfo.InvariantCulture)));

        return identity;
    }
}
