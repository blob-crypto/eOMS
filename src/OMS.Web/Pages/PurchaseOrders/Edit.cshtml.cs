using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.PurchaseOrders;

public class EditModel(AppDbContext db, CurrentUserContext cu, InventoryService inventory) : PurchaseEditModel(db, cu, inventory)
{
    public override string ListPage => "/PurchaseOrders/Index";
    public override string Noun => "purchase order";
    protected override string NumberCode => "PO";
    protected override string ActionSuffix => "PO";
    protected override PurchaseHeaderBase NewHeader() => new PurchaseHeader();
    protected override PurchaseLineBase CreateLine() => new PurchaseLine();
    protected override IEnumerable<PurchaseLineBase> LinesOf(PurchaseHeaderBase header) => ((PurchaseHeader)header).Lines;

    protected override async Task<PurchaseHeaderBase?> FindAsync(string companyId, string? documentNo, bool tracked)
    {
        var q = Db.PurchaseHeaders.Include(x => x.Lines).Where(x => x.CompanyId == companyId && x.DocumentNo == documentNo);
        return await (tracked ? q : q.AsNoTracking()).FirstOrDefaultAsync();
    }

    protected override void SetLines(PurchaseHeaderBase header, List<PurchaseLineBase> lines)
    {
        var h = (PurchaseHeader)header;
        Db.PurchaseLines.RemoveRange(h.Lines);
        Db.PurchaseLines.AddRange(lines.Cast<PurchaseLine>().ToList());
    }

    protected override Task<string?> LastDocumentNoAsync(string companyId, string prefix) => DocumentNumbers.LastPurchaseOrderAsync(Db, companyId, prefix);
}
