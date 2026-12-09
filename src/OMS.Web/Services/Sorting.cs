using System.Linq.Expressions;

namespace OMS.Web.Services;

/// <summary>A grid's current sort, read from the query string (?sort=key&amp;dir=asc|desc). Unknown keys fall back to the default.</summary>
public record SortState(string Key, bool Desc)
{
    public static SortState From(string? sort, string? dir, string defaultKey, bool defaultDesc, IReadOnlyCollection<string> keys)
    {
        var key = keys.FirstOrDefault(k => string.Equals(k, sort, StringComparison.OrdinalIgnoreCase));
        if (key == null) return new SortState(defaultKey, defaultDesc);
        return new SortState(key, !string.Equals(dir, "asc", StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>One sortable column heading for <c>Shared/_SortHeader</c>. <paramref name="FirstDesc"/>: the first click sorts descending
/// (dates, numbers and amounts), otherwise ascending.</summary>
public record SortHeader(string Key, string Label, SortState Current, string? CssClass = null, bool FirstDesc = false);

/// <summary>The sortable columns of one grid: key → expression, a default sort and a unique tie-breaker (same direction) so paging is
/// stable. Only keys added here are accepted from the query string. Sorting happens in the database, before paging.</summary>
public sealed class SortMap<T>(string defaultKey, bool defaultDesc)
{
    private sealed record Entry(Func<IQueryable<T>, bool, IOrderedQueryable<T>> First, Func<IOrderedQueryable<T>, bool, IOrderedQueryable<T>> Then);
    private readonly Dictionary<string, Entry> entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Entry> ties = new();

    private static Entry Make<TKey>(Expression<Func<T, TKey>> by) =>
        new((q, desc) => desc ? q.OrderByDescending(by) : q.OrderBy(by), (q, desc) => desc ? q.ThenByDescending(by) : q.ThenBy(by));

    public SortMap<T> Add<TKey>(string key, Expression<Func<T, TKey>> by) { entries[key] = Make(by); return this; }
    /// <summary>Adds a tie-breaker; several are applied in the order added (together they must be unique).</summary>
    public SortMap<T> TieBreak<TKey>(Expression<Func<T, TKey>> by) { ties.Add(Make(by)); return this; }

    public SortState Resolve(string? sort, string? dir) => SortState.From(sort, dir, defaultKey, defaultDesc, entries.Keys);

    public IOrderedQueryable<T> Apply(IQueryable<T> query, SortState sort)
    {
        var ordered = entries[sort.Key].First(query, sort.Desc);
        foreach (var t in ties) ordered = t.Then(ordered, sort.Desc);
        return ordered;
    }
}
