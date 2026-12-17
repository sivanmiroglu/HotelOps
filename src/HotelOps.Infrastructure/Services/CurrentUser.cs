using System.Globalization;
using System.Security.Claims;
using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Common.Security;
using Microsoft.AspNetCore.Http;

namespace HotelOps.Infrastructure.Services;

/// <summary>
/// ICurrentUser'ın HTTP isteğinden okuyan implementasyonu.
/// API'de claim'ler JWT'den ("sub", "role"), MVC'de cookie'den (ClaimTypes.NameIdentifier, ClaimTypes.Role) gelir;
/// iki ihtimali de destekliyoruz.
/// </summary>
public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public string? UserId =>
        Principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? Principal?.FindFirstValue("sub");

    public string? Email =>
        Principal?.FindFirstValue(ClaimTypes.Email) ?? Principal?.FindFirstValue("email");

    public long? HotelId =>
        long.TryParse(Principal?.FindFirstValue(HotelOpsClaimTypes.HotelId), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)
            ? id
            : null;

    public IReadOnlyCollection<string> Roles =>
        Principal?.Claims
            .Where(c => c.Type is ClaimTypes.Role or "role")
            .Select(c => c.Value)
            .Distinct()
            .ToArray() ?? [];

    public bool IsInRole(string role) => Roles.Contains(role);
}
