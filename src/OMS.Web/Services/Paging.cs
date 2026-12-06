using Microsoft.EntityFrameworkCore;

namespace OMS.Web.Services;

/// <summary>Paging state for a list screen. Page size is one of Paging.Sizes (default 50).</summary>
public record Pager(int PageNo, int PageSize, int Total)
{
    public int Pages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
    public int From => Total == 0 ? 0 : (PageNo - 1) * PageSize + 1;
    public int To => Math.Min(Total, PageNo * PageSize);
}

public static class Paging
{
    public const int DefaultSize = 50;
    public static readonly int[] Sizes = { 50, 100, 150, 200 };

    public static int NormalizeSize(int size) => Sizes.Contains(size) ? size : DefaultSize;

    /// <summary>Counts, clamps the requested page into range and loads just that page of an ordered query.</summary>
    public static async Task<(List<T> Items, Pager Pager)> ToPagedAsync<T>(this IQueryable<T> ordered, int pageNo, int pageSize)
    {
        pageSize = NormalizeSize(pageSize);
        var total = await ordered.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        pageNo = Math.Clamp(pageNo, 1, pages);
        var items = await ordered.Skip((pageNo - 1) * pageSize).Take(pageSize).ToListAsync();
        return (items, new Pager(pageNo, pageSize, total));
    }
}
