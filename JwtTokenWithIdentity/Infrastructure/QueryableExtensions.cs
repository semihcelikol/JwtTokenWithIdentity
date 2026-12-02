using JwtTokenWithIdentity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace JwtTokenWithIdentity.Infrastructure;

public static class QueryableExtensions
{
    /// <summary>
    /// Counts and pages in the database, so only one page of rows is ever loaded.
    /// The query must already be ordered, otherwise pages are not stable.
    /// </summary>
    public static async Task<PagedResponse<T>> ToPagedResponseAsync<T>(
        this IQueryable<T> query,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);

        return new PagedResponse<T>(items, page.Page, page.PageSize, totalCount);
    }
}
