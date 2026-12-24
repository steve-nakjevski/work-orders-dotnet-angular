namespace WorkOrders.Application;

/// <summary>One page of a list. Total counts all rows that match the filters, not only this page.</summary>
public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);
