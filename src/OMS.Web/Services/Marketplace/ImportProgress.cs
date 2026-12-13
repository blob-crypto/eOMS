using System.Collections.Concurrent;

namespace OMS.Web.Services.Marketplace;

/// <summary>What a running marketplace import is doing, for the "Processing" prompt on SO Overview. Kept in memory only, per user and
/// progress id (a GUID made by the page). Texts name the API and the step; they never carry a query string, key or token.</summary>
public sealed class ImportProgressStore
{
    public sealed record Step(string Api, string Text, DateTime At);

    public sealed class Entry
    {
        private readonly List<Step> steps = new();
        public DateTime Touched { get; private set; } = DateTime.UtcNow;

        public void Add(Step step) { lock (steps) { steps.Add(step); Touched = step.At; } }
        public Step[] Read() { lock (steps) return steps.ToArray(); }
    }

    private static readonly TimeSpan Keep = TimeSpan.FromMinutes(30);
    private readonly ConcurrentDictionary<(string User, Guid Id), Entry> entries = new();

    public Entry Create(string userId, Guid id)
    {
        foreach (var old in entries.Where(e => e.Value.Touched < DateTime.UtcNow - Keep).ToList()) entries.TryRemove(old.Key, out _);
        return entries[(userId, id)] = new Entry();
    }

    public Step[] Read(string userId, Guid id) => entries.TryGetValue((userId, id), out var e) ? e.Read() : [];
}

/// <summary>The import of the current request (scoped). Until <see cref="Start"/> is called every report does nothing.</summary>
public sealed class ImportProgress(ImportProgressStore store)
{
    private ImportProgressStore.Entry? entry;
    private string api = "";
    private int calls;

    public void Start(string userId, Guid id) => entry = store.Create(userId, id);

    /// <summary>A marketplace API call is about to be sent.</summary>
    public void Calling(string apiName)
    {
        api = $"{apiName} (call {++calls})";
        Add(api, "Request sent; waiting for the response");
    }

    /// <summary>A step of the call named by the last <see cref="Calling"/> (reading the answer, waiting before a repeat, ...).</summary>
    public void Call(string text) => Add(api, text);

    /// <summary>Work inside OMS, between or after the API calls.</summary>
    public void Work(string text) => Add("", text);

    private void Add(string apiName, string text) => entry?.Add(new ImportProgressStore.Step(apiName, text, DateTime.UtcNow));
}
