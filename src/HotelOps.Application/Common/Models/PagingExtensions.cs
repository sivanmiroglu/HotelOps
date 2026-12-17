using Microsoft.EntityFrameworkCore;

namespace HotelOps.Application.Common.Models;

public static class PagingExtensions
{
    /// <summary>
    /// Sayfalamayı SQL tarafında yapar (Doküman Bölüm 41): önce COUNT, sonra OFFSET/FETCH.
    /// Tüm tabloyu belleğe çekip orada Skip/Take yapmayız.
    /// </summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, PagedQuery paging, CancellationToken cancellationToken = default)
    {
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((paging.PageNumber - 1) * paging.PageSize)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<T>(items, paging.PageNumber, paging.PageSize, total);
    }
}
