using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Pages.SalesOrders;
using OMS.Web.Services;

namespace OMS.Web.Pages.DraftOrders;

public class EditModel(AppDbContext db, CurrentUserContext cu, InventoryService inventory) : OrderEditModel(db, cu, inventory)
{
    public override string ListPage => "/DraftOrders/Index";
    public override string Noun => "draft sales order";
    public override bool UsesShipTo => false;
    // Drafts are for offline orders only: marketplace web stores are not offered or accepted.
    protected override bool AllowsWebStore(CompanyWebStore webStore) => webStore.Portal == WebStorePortals.Offline;
    protected override string NumberCode => "DSO";
    protected override string ActionSuffix => "Draft SO";
    protected override SalesHeaderBase NewHeader() => new SalesHeaderDraft();
    protected override SalesLineBase CreateLine() => new SalesLineDraft();
    protected override IEnumerable<SalesLineBase> LinesOf(SalesHeaderBase header) => ((SalesHeaderDraft)header).Lines;

    protected override async Task<SalesHeaderBase?> FindAsync(string companyId, string? documentNo, bool tracked)
    {
        var q = Db.SalesHeaderDrafts.Include(x => x.Lines).Where(x => x.CompanyId == companyId && x.DocumentNo == documentNo);
        return await (tracked ? q : q.AsNoTracking()).FirstOrDefaultAsync();
    }

    protected override void SetLines(SalesHeaderBase header, List<SalesLineBase> lines)
    {
        var h = (SalesHeaderDraft)header;
        Db.SalesLineDrafts.RemoveRange(h.Lines);
        var added = lines.Cast<SalesLineDraft>().ToList();
        Db.SalesLineDrafts.AddRange(added);
    }

    protected override Task<string?> LastDocumentNoAsync(string companyId, string prefix) =>
        Db.SalesHeaderDrafts.Where(h => h.CompanyId == companyId && h.DocumentNo.StartsWith(prefix)).MaxAsync(h => (string?)h.DocumentNo);
}
