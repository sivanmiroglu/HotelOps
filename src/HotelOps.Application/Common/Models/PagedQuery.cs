namespace HotelOps.Application.Common.Models;

/// <summary>
/// Liste endpoint'lerinin ortak query parametreleri (Doküman Bölüm 19).
/// pageSize en fazla 100 olabilir; daha büyük değer gelirse 100'e çekilir.
/// </summary>
public record PagedQuery
{
    public const int MaxPageSize = 100;
    private int _pageNumber = 1;
    private int _pageSize = 20;

    public int PageNumber { get => _pageNumber; init => _pageNumber = value < 1 ? 1 : value; }
    public int PageSize { get => _pageSize; init => _pageSize = Math.Clamp(value, 1, MaxPageSize); }
    public string? Search { get; init; }
    public string? SortBy { get; init; }
    public string? SortDirection { get; init; }

    public bool IsDescending => string.Equals(SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
}
