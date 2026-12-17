using HotelOps.Application.Common.Interfaces;
using HotelOps.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HotelOps.Infrastructure.Services;

public sealed class UserDirectory(UserManager<ApplicationUser> userManager) : IUserDirectory
{
    public async Task<IReadOnlyList<UserLookupDto>> GetHotelUsersInRoleAsync(long hotelId, string role, CancellationToken ct = default) =>
        (await userManager.GetUsersInRoleAsync(role))
            .Where(u => u.HotelId == hotelId && u.IsActive)
            .OrderBy(u => u.FirstName)
            .Select(u => new UserLookupDto(u.Id, u.FullName, u.Email!))
            .ToList();

    public async Task<IReadOnlyDictionary<string, string>> GetNamesAsync(IEnumerable<string> userIds, CancellationToken ct = default)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<string, string>();
        return await userManager.Users.Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FirstName + " " + u.LastName, ct);
    }
}
