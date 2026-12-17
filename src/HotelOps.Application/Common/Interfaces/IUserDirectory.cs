namespace HotelOps.Application.Common.Interfaces;

public sealed record UserLookupDto(string Id, string FullName, string Email);

/// <summary>Identity kullanıcılarını Application'a açan dar arayüz (görev atama için).</summary>
public interface IUserDirectory
{
    Task<IReadOnlyList<UserLookupDto>> GetHotelUsersInRoleAsync(long hotelId, string role, CancellationToken ct = default);
    Task<IReadOnlyDictionary<string, string>> GetNamesAsync(IEnumerable<string> userIds, CancellationToken ct = default);
}
