using Microsoft.EntityFrameworkCore;

namespace Approvals.Api.Common.Pagination;

public static class QueryableExtensions
{
    // The query must already be ordered, or pages can overlap.
    public static async Task<PagedResponse<T>> ToPagedResponseAsync<T>(
        this IQueryable<T> query, PageQuery page, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((page.Page - 1) * page.PageSize)
            .Take(page.PageSize)
            .ToListAsync(ct);

        return new PagedResponse<T>(items, page.Page, page.PageSize, total);
    }
}
