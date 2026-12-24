using Microsoft.EntityFrameworkCore;
using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application;

/// <summary>The page rules and the page query, the same for every list.</summary>
public static class Paging
{
    public static Rules Page(this Rules rules, int? page, int? pageSize) =>
        rules
            .Range("page", page ?? 1, 1, Limits.PageMax)
            .Range("pageSize", pageSize ?? Limits.PageSizeDefault, 1, Limits.PageSizeMax);

    /// <summary>The query must be sorted, and the sort must end in a unique column. Otherwise a row can show on two pages or on none.</summary>
    public static Task<PagedResponse<T>> ToPageAsync<T>(
        this IQueryable<T> sorted, int? page, int? pageSize, CancellationToken cancellationToken) =>
        sorted.ToPageAsync(page, pageSize, rows => rows, cancellationToken);

    /// <summary>
    /// The same for a list that looks up more for each row. <paramref name="select"/> gets only the rows of the page,
    /// so nothing is looked up for the rows before it.
    /// </summary>
    public static async Task<PagedResponse<TItem>> ToPageAsync<TRow, TItem>(
        this IQueryable<TRow> sorted,
        int? page,
        int? pageSize,
        Func<IQueryable<TRow>, IQueryable<TItem>> select,
        CancellationToken cancellationToken)
    {
        var number = page ?? 1;
        var size = pageSize ?? Limits.PageSizeDefault;

        var total = await sorted.CountAsync(cancellationToken);
        var items = await select(sorted.Skip((number - 1) * size).Take(size)).ToListAsync(cancellationToken);

        return new PagedResponse<TItem>(items, number, size, total);
    }
}
