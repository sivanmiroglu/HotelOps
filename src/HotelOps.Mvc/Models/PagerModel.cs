using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.WebUtilities;

namespace HotelOps.Mvc.Models;

public sealed class PagerModel(HttpRequest request, int pageNumber, int totalPages, int totalCount)
{
    public int PageNumber { get; } = pageNumber;
    public int TotalPages { get; } = totalPages;
    public int TotalCount { get; } = totalCount;

    public string UrlFor(int page)
    {
        var query = QueryHelpers.ParseQuery(request.QueryString.Value);
        var builder = new QueryBuilder(query.Where(q => q.Key != "pageNumber").SelectMany(q => q.Value, (q, v) => KeyValuePair.Create(q.Key, v ?? "")));
        builder.Add("pageNumber", page.ToString());
        return request.Path + builder.ToQueryString().Value;
    }
}
