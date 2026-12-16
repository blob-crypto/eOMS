using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using static OMS.Web.Services.Import.OrderImportSupport;

namespace OMS.Web.Services.Import;

/// <summary>Imports new sales orders, or draft sales orders (<paramref name="draft"/>), into the current company: one row per line, grouped
/// into orders by External Document No (see <see cref="OrderImportSupport"/>). Same rules as the edit screen: a web store of the company
/// (drafts: OFFLINE only), a store location, the customer from a Ship-To (sales orders only) or typed in, items (active or not) in one of their units.
/// An External Document No already used by an order of that kind is refused, so a file cannot be imported twice. New orders are OPEN.</summary>
public class SalesOrderImporter(AppDbContext db, InventoryService inventory, bool draft) : IImporter
{
    private string Noun => draft ? "draft sales order" : "sales order";

    public string Title => draft ? "Import draft sales orders" : "Import sales orders";
    public string Purpose => draft ? "OMS.DraftOrders.Import" : "OMS.SalesOrders.Import";
    public string TemplateFileName => draft ? "draft-sales-order-import-template.xlsx" : "sales-order-import-template.xlsx";
    public string SheetName => draft ? "Draft sales orders" : "Sales orders";
    public int MaxRows => 5000;
    public string Help => $"One row per order line; rows with the same External Document No become one {Noun} (number {(draft ? "DSO" : "SO")}-yy-nnnnnn, status OPEN). "
        + "Order columns (web store, location, date, customer, remarks...) may be filled on the first row of the order only. "
        + (draft ? "Only OFFLINE web stores can be used. The customer is typed in: name, address line 1, postal code and country are required. "
                 : "For the customer, give a Ship-To ID (its address is copied and the customer columns are ignored) or type in name, address line 1, postal code and country. ")
        + "Unit price blank = RSP x the unit's factor. An External Document No already used by another " + Noun + " is refused.";
    public string AcceptLabel(ImportCheck check) => $"Accept and import {(check.Plan as List<Plan>)?.Count ?? 0} {Noun}(s)";

    public IReadOnlyList<ImportColumn> Columns => draft ? DraftColumns : SalesColumns;

    private static readonly ImportColumn[] Common =
    [
        new(ExtKey, "External Document No", "Required. Groups the rows of one order: every row with the same value is a line of the same order. Max 100 characters. Must not already be used by another order of this kind.", true, "externaldocno", "externalorderno", "orderref"),
        new("WebStoreId", "Web Store", "Required (on at least one row of the order). A web store ID of this company.", true, "webstore", "webstoreid"),
        new("LocationId", "Location", "Required (on at least one row of the order). A location of this company's stores.", true, "location", "locationid"),
        new("OrderDate", "Order Date", "Optional. A date, for example 2026-12-31 or 31/12/2026. Blank = today.", false, "date")
    ];
    private static readonly ImportColumn[] Customer =
    [
        new("CustomerName1", "Customer Name 1", "Required unless a Ship-To ID is given. Max 100 characters.", false, "customer", "customername", "name"),
        new("CustomerName2", "Customer Name 2", "Optional. Max 100 characters.", false, "name2"),
        new("Phone", "Phone", "Optional. Max 50 characters."),
        new("Email", "Email", "Optional. Max 200 characters."),
        new("Address1", "Address Line 1", "Required unless a Ship-To ID is given. Max 300 characters.", false, "address", "address1"),
        new("Address2", "Address Line 2", "Optional. Max 300 characters.", false, "address2"),
        new("City", "City", "Optional. Max 100 characters."),
        new("State", "State", "Optional. Max 100 characters."),
        new("PostalCode", "Postal Code", "Required unless a Ship-To ID is given. Max 20 characters.", false, "postcode", "zip", "zipcode"),
        new("Country", "Country", "Required unless a Ship-To ID is given. A country name or 2-letter code from the country list.", false, "countrycode"),
        new("Remarks", "Remarks", "Optional. Max 1000 characters."),
        new("OrderNotes", "Order Notes", "Optional. Max 50 characters.", false, "notes")
    ];
    private static readonly ImportColumn[] Lines =
    [
        new("ItemNo", "Item No", "Required. An item of this company.", true, "item", "sku", "itemidsku", "itemid"),
        new("UOM", "UOM", "Optional. The unit of this line: the item's base unit or one of its unit conversions. Blank = base unit.", false, "unit"),
        new("Quantity", "Quantity", "Required. A whole number of at least 1, in the line's unit.", true, "qty"),
        new("UnitPrice", "Unit Price", "Optional. Price per unit of this line, 0 or more (rounded to 2 decimals). Blank = RSP x the unit's factor.", false, "price")
    ];
    private static readonly ImportColumn[] Shipping =
    [
        new("CarrierName", "Carrier Name", "Optional. Max 50 characters.", false, "carrier"),
        new("PackageTrackingNo", "Package Tracking No", "Optional. Max 50 characters.", false, "trackingno", "tracking")
    ];
    private static readonly ImportColumn[] SalesColumns =
    [
        .. Common,
        new("ShipToId", "Ship-To ID", "Optional. A Ship-To of this company: its name and address are copied to the order and the customer columns are ignored. Blank = type the customer in.", false, "shipto"),
        .. Customer,
        .. Shipping,
        .. Lines
    ];
    private static readonly ImportColumn[] DraftColumns = [.. Common, .. Customer, .. Shipping, .. Lines];

    public IReadOnlyList<(string Key, string Header, string? Css)> ReviewColumns { get; } =
    [
        (ExtKey, "External Document No", "fw-semibold"), ("WebStoreId", "Web Store", null), ("LocationId", "Location", null), ("OrderDate", "Order Date", null),
        ("Customer", "Customer", null), ("Country", "Country", null), ("ItemNo", "Item No", null), ("UOM", "UOM", null),
        ("Quantity", "Quantity", "text-end"), ("UnitPrice", "Unit Price", "text-end")
    ];

    private static readonly Dictionary<string, string> CustomerLabels = new()
    {
        ["CustomerName1"] = "Customer name 1", ["CustomerName2"] = "Customer name 2", ["Phone"] = "Phone", ["Email"] = "Email", ["Address1"] = "Address line 1", ["Address2"] = "Address line 2",
        ["City"] = "City", ["State"] = "State", ["PostalCode"] = "Postal code", ["Country"] = "Country"
    };

    /// <summary>One order to create.</summary>
    public sealed class Plan
    {
        public string Ext = "", WebStoreId = "", LocationId = "";
        public DateTime OrderDate;
        public Models.ShipTo? ShipTo;
        public string CustomerName1 = "", CustomerName2 = "", Phone = "", Email = "", Address1 = "", Address2 = "", City = "", State = "", PostalCode = "", Country = "";
        public string Remarks = "", OrderNotes = "", CarrierName = "", PackageTrackingNo = "";
        public List<LinePlan> Lines = new();
    }

    public async Task<ImportCheck> CheckAsync(string companyId, List<ImportRaw> rows)
    {
        var check = new ImportCheck();
        var errors = rows.ToDictionary(r => r.Row, _ => new List<string>());
        var show = rows.ToDictionary(r => r.Row, r => new Dictionary<string, string>(r.F));
        var items = await ItemsAsync(db, companyId);
        var bundles = await Bundles.LoadAsync(db, companyId);
        var webStores = (await db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == companyId).ToListAsync())
            .Where(w => !draft || w.Portal == WebStorePortals.Offline).ToList();
        var locations = await inventory.NonMrbLocationIds(companyId).Distinct().ToListAsync();
        var shipTos = draft ? [] : await db.ShipTos.AsNoTracking().Where(s => s.CompanyId == companyId).ToListAsync();
        var countries = await Lookups.CountriesAsync(db);
        var exts = rows.Select(r => r[ExtKey]).Where(x => x.Length > 0).Distinct().ToList();
        var used = draft
            ? await db.SalesHeaderDrafts.AsNoTracking().Where(h => h.CompanyId == companyId && exts.Contains(h.ExternalDocumentNo!)).Select(h => new { h.ExternalDocumentNo, h.DocumentNo }).ToListAsync()
            : await db.SalesHeaders.AsNoTracking().Where(h => h.CompanyId == companyId && exts.Contains(h.ExternalDocumentNo!)).Select(h => new { h.ExternalDocumentNo, h.DocumentNo }).ToListAsync();
        var usedBy = used.GroupBy(u => u.ExternalDocumentNo!, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().DocumentNo, StringComparer.OrdinalIgnoreCase);

        var plans = new List<Plan>();
        foreach (var group in Group(rows))
        {
            var ge = errors[group[0].Row];   // order-level problems are shown on the order's first row
            string H(string key, string label) => Header(group, key, label, errors);
            var p = new Plan { Ext = group[0][ExtKey] };
            if (p.Ext.Length == 0) ge.Add("External Document No is missing (it groups the rows of one order).");
            else
            {
                MaxLen(ge, p.Ext, "External Document No", 100);
                if (usedBy.TryGetValue(p.Ext, out var doc)) ge.Add($"External Document No '{p.Ext}' is already used by {Noun} {doc}.");
            }

            var ws = H("WebStoreId", "Web store");
            var store = webStores.FirstOrDefault(w => w.WebStoreId.Equals(ws, StringComparison.OrdinalIgnoreCase));
            if (ws.Length == 0) ge.Add("Web store is missing.");
            else if (store == null) ge.Add(draft ? $"'{ws}' is not an OFFLINE web store of this company." : $"'{ws}' is not a web store of this company.");
            p.WebStoreId = store?.WebStoreId ?? ws;

            var loc = H("LocationId", "Location");
            var location = locations.FirstOrDefault(l => l.Equals(loc, StringComparison.OrdinalIgnoreCase));
            if (loc.Length == 0) ge.Add("Location is missing.");
            else if (location == null) ge.Add($"'{loc}' is not a sales location of this company's stores.");
            p.LocationId = location ?? loc;

            p.OrderDate = Date(H("OrderDate", "Order date"), "Order date", DateTime.Today, ge) ?? DateTime.Today;

            var shipToId = draft ? "" : H("ShipToId", "Ship-To ID");
            var c = CustomerLabels.ToDictionary(k => k.Key, k => H(k.Key, k.Value));
            if (shipToId.Length > 0)
            {
                p.ShipTo = shipTos.FirstOrDefault(s => s.ShipToId.Equals(shipToId, StringComparison.OrdinalIgnoreCase));
                if (p.ShipTo == null) ge.Add($"Ship-To '{shipToId}' does not exist in this company.");
                else
                    foreach (var (label, value) in new[] { ("customer name 1", p.ShipTo.CustomerName1), ("address line 1", p.ShipTo.Address1), ("postal code", p.ShipTo.PostalCode), ("country", p.ShipTo.Country) })
                        if (string.IsNullOrWhiteSpace(value)) ge.Add($"Ship-To {p.ShipTo.ShipToId} has no {label}; add it under Setup → Ship-To or type the customer in.");
            }
            else
            {
                foreach (var (key, label) in new[] { ("CustomerName1", "Customer name 1"), ("Address1", "Address line 1"), ("PostalCode", "Postal code") })
                    if (c[key].Length == 0) ge.Add($"{label} is missing.");
                var country = Lookups.Country(ge, countries, c["Country"], required: true);
                if (country != null) c["Country"] = country.Country;
            }
            foreach (var (key, label, max) in new[] { ("CustomerName1", "Customer name 1", 100), ("CustomerName2", "Customer name 2", 100), ("Phone", "Phone", 50), ("Email", "Email", 200), ("Address1", "Address line 1", 300),
                         ("Address2", "Address line 2", 300), ("City", "City", 100), ("State", "State", 100), ("PostalCode", "Postal code", 20) })
                MaxLen(ge, c[key], label, max);
            (p.CustomerName1, p.CustomerName2, p.Phone, p.Email, p.Address1, p.Address2, p.City, p.State, p.PostalCode, p.Country) =
                (c["CustomerName1"], c["CustomerName2"], c["Phone"], c["Email"], c["Address1"], c["Address2"], c["City"], c["State"], c["PostalCode"], c["Country"]);
            p.Remarks = H("Remarks", "Remarks"); MaxLen(ge, p.Remarks, "Remarks", 1000);
            p.OrderNotes = H("OrderNotes", "Order notes"); MaxLen(ge, p.OrderNotes, "Order notes", 50);
            p.CarrierName = H("CarrierName", "Carrier name"); MaxLen(ge, p.CarrierName, "Carrier name", 50);
            p.PackageTrackingNo = H("PackageTrackingNo", "Package tracking no"); MaxLen(ge, p.PackageTrackingNo, "Package tracking no", 50);

            var orderable = bundles.Overlay(items, p.WebStoreId);
            foreach (var r in group)
            {
                var line = Line(r, errors[r.Row], orderable, withPrice: true);
                if (line != null && bundles.Find(p.WebStoreId, line.Item.Id) is { } b && (long)line.Quantity * b.Parts.Max(x => x.Quantity) > int.MaxValue)
                {
                    errors[r.Row].Add("Quantity is too large."); line = null;
                }
                if (line != null) p.Lines.Add(line);
                var s = show[r.Row];
                s[ExtKey] = p.Ext; s["WebStoreId"] = p.WebStoreId; s["LocationId"] = p.LocationId; s["OrderDate"] = p.OrderDate.ToString("d MMM yyyy");
                s["Customer"] = p.ShipTo != null ? $"{p.ShipTo.ShipToId} · {p.ShipTo.CustomerName1}" : p.CustomerName1;
                s["Country"] = p.ShipTo?.Country ?? p.Country;
                if (line != null)
                {
                    s["ItemNo"] = line.Item.Id; s["UOM"] = line.Uom;
                    s["UnitPrice"] = (line.UnitPrice ?? line.Item.Rsp * line.Factor).ToString("N2") + (line.UnitPrice == null ? " (RSP)" : "");
                }
            }
            if (group.All(r => errors[r.Row].Count == 0)) plans.Add(p);
        }
        foreach (var r in rows) check.Lines.Add(new ImportLine(r.Row, show[r.Row], errors[r.Row]));
        check.Plan = plans;
        check.Summary = $"{plans.Count} {Noun}(s) with {plans.Sum(p => p.Lines.Count)} line(s)";
        return check;
    }

    public async Task<(string? Message, List<string> Errors)> SaveAsync(string companyId, string userId, ImportCheck check)
    {
        var plans = (List<Plan>)check.Plan!;
        var localExport = draft ? null : await LocalExport.LoadAsync(db);
        var items = await ItemsAsync(db, companyId);
        var bundles = await Bundles.LoadAsync(db, companyId);
        for (var attempt = 0; ; attempt++)
        {
            var prefix = DocumentNumbers.Prefix(draft ? "DSO" : "SO");
            var last = draft
                ? await db.SalesHeaderDrafts.Where(h => h.CompanyId == companyId && h.DocumentNo.StartsWith(prefix)).MaxAsync(h => (string?)h.DocumentNo)
                : await DocumentNumbers.LastSalesOrderAsync(db, prefix);
            var numbers = new List<string>();
            var now = DateTime.UtcNow;
            foreach (var p in plans)
            {
                last = DocumentNumbers.Next(prefix, last);
                numbers.Add(last);
                SalesHeaderBase h = draft ? new SalesHeaderDraft() : new SalesHeader();
                h.CompanyId = companyId; h.DocumentNo = last; h.Status = "OPEN"; h.ActionTaken = draft ? "Import Draft SO" : "Import SO"; h.DocumentDate = DateTime.Now;
                h.WebStoreId = p.WebStoreId; h.OrderDate = p.OrderDate; h.ExternalDocumentNo = p.Ext; h.LocationId = p.LocationId;
                h.Remarks = p.Remarks; h.OrderNotes = p.OrderNotes; h.CarrierName = p.CarrierName; h.PackageTrackingNo = p.PackageTrackingNo; h.UpdatedOn = now; h.UpdatedBy = userId;
                if (p.ShipTo is { } st)
                {
                    h.CustomerName1 = st.CustomerName1; h.CustomerName2 = st.CustomerName2; h.Phone = st.Phone; h.Email = st.Email; h.Address1 = st.Address1; h.Address2 = st.Address2;
                    h.City = st.City; h.State = st.State; h.PostalCode = st.PostalCode; h.Country = st.Country;
                }
                else
                {
                    h.CustomerName1 = p.CustomerName1; h.CustomerName2 = p.CustomerName2; h.Phone = p.Phone; h.Email = p.Email; h.Address1 = p.Address1; h.Address2 = p.Address2;
                    h.City = p.City; h.State = p.State; h.PostalCode = p.PostalCode; h.Country = p.Country;
                }
                var no = 0;
                foreach (var l in p.Lines)
                {
                    SalesLineBase line = draft ? new SalesLineDraft() : new SalesLine();
                    var price = l.UnitPrice ?? Math.Round(l.Item.Rsp * l.Factor, 2);   // RSP is per base unit
                    line.CompanyId = companyId; line.DocumentNo = last; line.DocumentLineNo = no += DocumentLines.Step; line.ItemNo = l.Item.Id; line.ItemName = l.Item.Name;
                    line.UOM = l.Uom; line.Quantity = l.Quantity; line.BaseUOM = l.Item.BaseUom; line.BaseQuantity = l.BaseQuantity;
                    line.UnitPrice = price; line.TotalPrice = price * l.Quantity;
                    if (line is SalesLine sl) ((SalesHeader)h).Lines.Add(sl); else ((SalesHeaderDraft)h).Lines.Add((SalesLineDraft)line);
                }
                if (h is SalesHeader so)
                {
                    so.IsAdHoc = p.ShipTo == null; so.ShipToId = p.ShipTo?.ShipToId ?? "";
                    bundles.ExpandOrder(so, items);   // bundle lines become their child items; weighs the order
                    so.LocalExport = localExport!.For(so.Country);
                }
                db.Add(h);
            }
            try { await db.SaveChangesAsync(); }   // one transaction: all orders or none
            catch (DbUpdateException) when (attempt < 3) { db.ChangeTracker.Clear(); continue; }   // someone took one of these numbers: number again
            var range = numbers.Count == 1 ? numbers[0] : $"{numbers[0]} to {numbers[^1]}";
            return ($"{numbers.Count} {Noun}(s) imported: {range}.", []);
        }
    }
}
