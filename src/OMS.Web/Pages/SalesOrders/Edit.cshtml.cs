using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.SalesOrders;

public class EditModel(AppDbContext db, CurrentUserContext cu, InventoryService inventory) : OrderEditModel(db, cu, inventory)
{
    public override string ListPage => From == "overview" ? "/SOOverview/Index" : "/SalesOrders/Index";
    public override string Noun => "sales order";
    protected override string NumberCode => "SO";
    protected override string ActionSuffix => "SO";
    protected override SalesHeaderBase NewHeader() => new SalesHeader();
    protected override SalesLineBase CreateLine() => new SalesLine();
    protected override IEnumerable<SalesLineBase> LinesOf(SalesHeaderBase header) => ((SalesHeader)header).Lines;

    protected override async Task<SalesHeaderBase?> FindAsync(string companyId, string? documentNo, bool tracked)
    {
        var q = Db.SalesHeaders.Include(x => x.Lines).Where(x => x.CompanyId == companyId && x.DocumentNo == documentNo);
        return await (tracked ? q : q.AsNoTracking()).FirstOrDefaultAsync();
    }

    protected override void SetLines(SalesHeaderBase header, List<SalesLineBase> lines)
    {
        var h = (SalesHeader)header;
        Db.SalesLines.RemoveRange(h.Lines);
        var added = lines.Cast<SalesLine>().ToList();
        Db.SalesLines.AddRange(added);
    }

    protected override Task<string?> LastDocumentNoAsync(string companyId, string prefix) => DocumentNumbers.LastSalesOrderAsync(Db, companyId, prefix);
}
