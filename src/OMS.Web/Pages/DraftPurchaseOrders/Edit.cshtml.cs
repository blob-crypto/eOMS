using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Pages.PurchaseOrders;
using OMS.Web.Services;

namespace OMS.Web.Pages.DraftPurchaseOrders;

public class EditModel(AppDbContext db, CurrentUserContext cu, InventoryService inventory) : PurchaseEditModel(db, cu, inventory)
{
    public override string ListPage => "/DraftPurchaseOrders/Index";
    public override string Noun => "draft purchase order";
    protected override string NumberCode => "DPO";
    protected override string ActionSuffix => "Draft PO";
    protected override PurchaseHeaderBase NewHeader() => new PurchaseHeaderDraft();
    protected override PurchaseLineBase CreateLine() => new PurchaseLineDraft();
    protected override IEnumerable<PurchaseLineBase> LinesOf(PurchaseHeaderBase header) => ((PurchaseHeaderDraft)header).Lines;

    protected override async Task<PurchaseHeaderBase?> FindAsync(string companyId, string? documentNo, bool tracked)
    {
        var q = Db.PurchaseHeaderDrafts.Include(x => x.Lines).Where(x => x.CompanyId == companyId && x.DocumentNo == documentNo);
        return await (tracked ? q : q.AsNoTracking()).FirstOrDefaultAsync();
    }

    protected override void SetLines(PurchaseHeaderBase header, List<PurchaseLineBase> lines)
    {
        var h = (PurchaseHeaderDraft)header;
        Db.PurchaseLineDrafts.RemoveRange(h.Lines);
        Db.PurchaseLineDrafts.AddRange(lines.Cast<PurchaseLineDraft>().ToList());
    }

    protected override Task<string?> LastDocumentNoAsync(string companyId, string prefix) =>
        Db.PurchaseHeaderDrafts.Where(h => h.CompanyId == companyId && h.DocumentNo.StartsWith(prefix)).MaxAsync(h => (string?)h.DocumentNo);
}
