namespace HotelOps.Mvc.Models;

public sealed class DashboardViewModel
{
    public required string FullName { get; init; }
    public required IReadOnlyCollection<string> Roles { get; init; }
    public string? HotelName { get; init; }
}
