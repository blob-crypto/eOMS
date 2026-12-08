using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.SOOverview;

public class IndexModel(AppDbContext db, CurrentUserContext cu, InventoryService inventory, ILogger<IndexModel> log) : PageModel
{
    private const string Release = "Release", ReOpen = "Re-Open";
    private const int MaxMessages = 30;
    /// <summary>Bulk actions offered for the ticked orders. Only Release and Re-Open do something so far.</summary>
    public static readonly string[] Actions = [Release, ReOpen, "Generate Picklist", "RTS MarketPlace"];

    public Company Company { get; private set; } = null!;
    public List<SalesOrderList.Row> Items { get; private set; } = new();
    public List<CompanyWebStore> WebStoreOptions { get; private set; } = new();
    public string? Q { get; private set; }
    public string? WebStore { get; private set; }
    public Pager Pager { get; private set; } = new(1, Paging.DefaultSize, 0);
    [TempData] public string? Message { get; set; }
    [TempData] public string[]? Errors { get; set; }

    public async Task OnGetAsync(string? q, string? webStore, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        Q = q; WebStore = webStore;
        (Items, Pager, WebStoreOptions) = await SalesOrderList.LoadAsync(db, Company.CompanyId, q, webStore, pageNo, pageSize, ["OPEN", "RELEASED"]);
    }

    public async Task<IActionResult> OnPostRunAsync(string? bulkAction, string[] selected, string? companyId)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var userId = cu.User!.Id;
        var orders = selected.Where(s => !string.IsNullOrEmpty(s)).Distinct().OrderBy(s => s).ToList();   // oldest order gets stock first

        // The list was shown for one company; document numbers repeat across companies, so never run it against another.
        if (companyId != cid) Errors = ["The selected company changed. Tick the orders again."];
        else if (!Actions.Contains(bulkAction)) Errors = ["Choose an action."];
        else if (orders.Count == 0) Errors = ["Tick at least one order."];
        else if (bulkAction is not (Release or ReOpen)) Errors = [$"{bulkAction} is not available yet."];
        else
        {
            var (done, verb) = bulkAction == Release ? ("Released", "released") : ("Re-opened", "re-opened");
            var changed = new List<string>();
            var errors = new List<string>();
            foreach (var no in orders)   // each order on its own: a failure leaves the others alone
            {
                try
                {
                    var problems = bulkAction == Release
                        ? await inventory.ReleaseOrderAsync(cid, userId, no)
                        : await inventory.ReopenOrderAsync(cid, userId, no);
                    if (problems.Count == 0) changed.Add(no);
                    else errors.AddRange(problems.Select(p => $"{no} not {verb}, {p}"));
                }
                catch (Exception ex)
                {
                    db.ChangeTracker.Clear();
                    log.LogError(ex, "{Action} of {Company} {DocumentNo} failed", bulkAction, cid, no);
                    errors.Add($"{no} not {verb}: something went wrong. Try again.");
                }
            }
            if (changed.Count > 0) Message = $"{done} {changed.Count} order{(changed.Count == 1 ? "" : "s")}: {string.Join(", ", changed.Take(MaxMessages))}{(changed.Count > MaxMessages ? ", ..." : "")}.";
            if (errors.Count > MaxMessages) errors = [.. errors.Take(MaxMessages), $"... and {errors.Count - MaxMessages} more."];
            if (errors.Count > 0) Errors = [.. errors];
        }
        // Back to the same filter and page.
        var back = new RouteValueDictionary(Request.Query.Where(x => x.Key != "handler").ToDictionary(x => x.Key, x => (object?)x.Value.ToString()));
        return RedirectToPage("Index", back);
    }
}
