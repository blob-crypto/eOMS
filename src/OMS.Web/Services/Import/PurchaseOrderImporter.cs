using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using static OMS.Web.Services.Import.OrderImportSupport;

namespace OMS.Web.Services.Import;

/// <summary>Imports new purchase orders, or draft purchase orders (<paramref name="draft"/>), into the current company: one row per line,
/// grouped into orders by External Document No (see <see cref="OrderImportSupport"/>). Same rules as the edit screen: a receiving location
/// of the company's stores, a supplier of the company or one typed in, active items in one of their units; no prices. An External Document No
/// already used by an order of that kind is refused. New orders are OPEN.</summary>
public class PurchaseOrderImporter(AppDbContext db, InventoryService inventory, bool draft) : IImporter
{
    private string Noun => draft ? "draft purchase order" : "purchase order";

    public string Title => draft ? "Import draft purchase orders" : "Import purchase orders";
    public string Purpose => draft ? "OMS.DraftPurchaseOrders.Import" : "OMS.PurchaseOrders.Import";
    public string TemplateFileName => draft ? "draft-purchase-order-import-template.xlsx" : "purchase-order-import-template.xlsx";
    public string SheetName => draft ? "Draft purchase orders" : "Purchase orders";
    public int MaxRows => 5000;
    public string Help => $"One row per order line; rows with the same External Document No become one {Noun} (number {(draft ? "DPO" : "PO")}-yy-nnnnnn, status OPEN). "
        + "Order columns (location, dates, supplier, remarks...) may be filled on the first row of the order only. For the supplier, give a Supplier ID "
        + "(its details are copied and the supplier columns are ignored) or type in name, address line 1, postal code and country. "
        + "An External Document No already used by another " + Noun + " is refused.";
    public string AcceptLabel(ImportCheck check) => $"Accept and import {(check.Plan as List<Plan>)?.Count ?? 0} {Noun}(s)";

    public IReadOnlyList<ImportColumn> Columns { get; } =
    [
        new(ExtKey, "External Document No", "Required. Groups the rows of one order: every row with the same value is a line of the same order. Max 100 characters. Must not already be used by another order of this kind.", true, "externaldocno", "orderref"),
        new("LocationId", "Location", "Required (on at least one row of the order). The receiving location: a location of this company's stores.", true, "location", "locationid"),
        new("OrderDate", "Order Date", "Optional. A date, for example 2026-12-31 or 31/12/2026. Blank = today.", false, "date"),
        new("ExpectedDate", "Expected Date", "Optional. The expected delivery date. Blank = none.", false, "expected"),
        new("SupplierId", "Supplier ID", "Optional. A supplier of this company: its details are copied to the order and the supplier columns are ignored. Blank = type the supplier in.", false, "supplier"),
        new("SupplierName1", "Supplier Name 1", "Required unless a Supplier ID is given. Max 100 characters.", false, "suppliername", "name"),
        new("SupplierName2", "Supplier Name 2", "Optional. Max 100 characters.", false, "name2"),
        new("ContactPerson", "Contact Person", "Optional. Max 150 characters.", false, "contact"),
        new("Phone", "Phone", "Optional. Max 50 characters."),
        new("Email", "Email", "Optional. Max 150 characters."),
        new("Address1", "Address Line 1", "Required unless a Supplier ID is given. Max 300 characters.", false, "address", "address1"),
        new("Address2", "Address Line 2", "Optional. Max 300 characters.", false, "address2"),
        new("City", "City", "Optional. Max 100 characters."),
        new("State", "State", "Optional. Max 100 characters."),
        new("PostalCode", "Postal Code", "Required unless a Supplier ID is given. Max 20 characters.", false, "postcode", "zip", "zipcode"),
        new("Country", "Country", "Required unless a Supplier ID is given. A country name or 2-letter code from the country list.", false, "countrycode"),
        new("Remarks", "Remarks", "Optional. Max 1000 characters."),
        new("OrderNotes", "Order Notes", "Optional. Max 50 characters.", false, "notes"),
        new("ItemNo", "Item No", "Required. An active item of this company.", true, "item", "sku", "itemidsku", "itemid"),
        new("UOM", "UOM", "Optional. The unit of this line: the item's base unit or one of its unit conversions. Blank = base unit.", false, "unit"),
        new("Quantity", "Quantity", "Required. A whole number of at least 1, in the line's unit.", true, "qty")
    ];

    public IReadOnlyList<(string Key, string Header, string? Css)> ReviewColumns { get; } =
    [
        (ExtKey, "External Document No", "fw-semibold"), ("LocationId", "Location", null), ("OrderDate", "Order Date", null), ("ExpectedDate", "Expected", null),
        ("Supplier", "Supplier", null), ("Country", "Country", null), ("ItemNo", "Item No", null), ("UOM", "UOM", null), ("Quantity", "Quantity", "text-end")
    ];

    private static readonly Dictionary<string, (string Label, int Max)> SupplierFields = new()
    {
        ["SupplierName1"] = ("Supplier name 1", 100), ["SupplierName2"] = ("Supplier name 2", 100), ["ContactPerson"] = ("Contact person", 150), ["Phone"] = ("Phone", 50), ["Email"] = ("Email", 150),
        ["Address1"] = ("Address line 1", 300), ["Address2"] = ("Address line 2", 300), ["City"] = ("City", 100), ["State"] = ("State", 100),
        ["PostalCode"] = ("Postal code", 20), ["Country"] = ("Country", 100)
    };

    /// <summary>One order to create.</summary>
    public sealed class Plan
    {
        public string Ext = "", LocationId = "", Remarks = "", OrderNotes = "";
        public DateTime OrderDate, ExpectedDate = new(1900, 1, 1);
        public Supplier? Supplier;
        public Dictionary<string, string> Typed = new();   // supplier details typed in (keys of SupplierFields)
        public List<LinePlan> Lines = new();
    }

    public async Task<ImportCheck> CheckAsync(string companyId, List<ImportRaw> rows)
    {
        var check = new ImportCheck();
        var errors = rows.ToDictionary(r => r.Row, _ => new List<string>());
        var show = rows.ToDictionary(r => r.Row, r => new Dictionary<string, string>(r.F));
        var items = await ActiveItemsAsync(db, companyId);
        var locations = await inventory.NonMrbLocationIds(companyId).Distinct().ToListAsync();
        var suppliers = await db.Suppliers.AsNoTracking().Where(s => s.CompanyId == companyId).ToListAsync();
        var countries = await Lookups.CountriesAsync(db);
        var exts = rows.Select(r => r[ExtKey]).Where(x => x.Length > 0).Distinct().ToList();
        var used = draft
            ? await db.PurchaseHeaderDrafts.AsNoTracking().Where(h => h.CompanyId == companyId && exts.Contains(h.ExternalDocumentNo!)).Select(h => new { h.ExternalDocumentNo, h.DocumentNo }).ToListAsync()
            : await db.PurchaseHeaders.AsNoTracking().Where(h => h.CompanyId == companyId && exts.Contains(h.ExternalDocumentNo!)).Select(h => new { h.ExternalDocumentNo, h.DocumentNo }).ToListAsync();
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

            var loc = H("LocationId", "Location");
            var location = locations.FirstOrDefault(l => l.Equals(loc, StringComparison.OrdinalIgnoreCase));
            if (loc.Length == 0) ge.Add("Location is missing.");
            else if (location == null) ge.Add($"'{loc}' is not a receiving location of this company's stores.");
            p.LocationId = location ?? loc;
            p.OrderDate = Date(H("OrderDate", "Order date"), "Order date", DateTime.Today, ge) ?? DateTime.Today;
            p.ExpectedDate = Date(H("ExpectedDate", "Expected date"), "Expected date", new DateTime(1900, 1, 1), ge) ?? new DateTime(1900, 1, 1);

            var supplierId = H("SupplierId", "Supplier ID");
            p.Typed = SupplierFields.ToDictionary(f => f.Key, f => H(f.Key, f.Value.Label));
            if (supplierId.Length > 0)
            {
                p.Supplier = suppliers.FirstOrDefault(s => s.SupplierId.Equals(supplierId, StringComparison.OrdinalIgnoreCase));
                if (p.Supplier == null) ge.Add($"Supplier '{supplierId}' does not exist in this company.");
                else
                {
                    foreach (var (label, value) in new[] { ("name", p.Supplier.Name), ("address line 1", p.Supplier.Address1), ("postal code", p.Supplier.PostalCode), ("country", p.Supplier.Country) })
                        if (string.IsNullOrWhiteSpace(value)) ge.Add($"Supplier {p.Supplier.SupplierId} has no {label}; add it under Setup → Suppliers or type the supplier in.");
                    if (p.Supplier.Name.Length > 100) ge.Add($"Supplier {p.Supplier.SupplierId} has a name longer than 100 characters, which does not fit an order's supplier name 1; shorten it under Setup → Suppliers or type the supplier in.");
                }
            }
            else
            {
                foreach (var key in new[] { "SupplierName1", "Address1", "PostalCode" })
                    if (p.Typed[key].Length == 0) ge.Add($"{SupplierFields[key].Label} is missing.");
                var country = Lookups.Country(ge, countries, p.Typed["Country"], required: true);
                if (country != null) p.Typed["Country"] = country.Country;
                foreach (var (key, (label, max)) in SupplierFields) MaxLen(ge, p.Typed[key], label, max);
            }
            p.Remarks = H("Remarks", "Remarks"); MaxLen(ge, p.Remarks, "Remarks", 1000);
            p.OrderNotes = H("OrderNotes", "Order notes"); MaxLen(ge, p.OrderNotes, "Order notes", 50);

            foreach (var r in group)
            {
                var line = Line(r, errors[r.Row], items, withPrice: false);
                if (line != null) p.Lines.Add(line);
                var s = show[r.Row];
                s[ExtKey] = p.Ext; s["LocationId"] = p.LocationId; s["OrderDate"] = p.OrderDate.ToString("d MMM yyyy");
                s["ExpectedDate"] = p.ExpectedDate.Year > 1900 ? p.ExpectedDate.ToString("d MMM yyyy") : "";
                s["Supplier"] = p.Supplier != null ? $"{p.Supplier.SupplierId} · {p.Supplier.Name}" : p.Typed["SupplierName1"];
                s["Country"] = p.Supplier?.Country ?? p.Typed["Country"];
                if (line != null) { s["ItemNo"] = line.Item.Id; s["UOM"] = line.Uom; }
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
        for (var attempt = 0; ; attempt++)
        {
            var prefix = DocumentNumbers.Prefix(draft ? "DPO" : "PO");
            var last = draft
                ? await db.PurchaseHeaderDrafts.Where(h => h.CompanyId == companyId && h.DocumentNo.StartsWith(prefix)).MaxAsync(h => (string?)h.DocumentNo)
                : await DocumentNumbers.LastPurchaseOrderAsync(db, companyId, prefix);
            var numbers = new List<string>();
            var now = DateTime.UtcNow;
            foreach (var p in plans)
            {
                last = DocumentNumbers.Next(prefix, last);
                numbers.Add(last);
                PurchaseHeaderBase h = draft ? new PurchaseHeaderDraft() : new PurchaseHeader();
                h.CompanyId = companyId; h.DocumentNo = last; h.Status = "OPEN"; h.ActionTaken = draft ? "Import Draft PO" : "Import PO"; h.DocumentDate = DateTime.Now;
                h.OrderDate = p.OrderDate; h.ExpectedDate = p.ExpectedDate; h.ExternalDocumentNo = p.Ext; h.LocationId = p.LocationId;
                h.Remarks = p.Remarks; h.OrderNotes = p.OrderNotes; h.UpdatedOn = now; h.UpdatedBy = userId;
                h.IsAdHoc = p.Supplier == null; h.SupplierId = p.Supplier?.SupplierId ?? "";
                if (p.Supplier is { } s)
                {
                    h.SupplierName1 = s.Name; h.SupplierName2 = ""; h.ContactPerson = s.ContactPerson; h.Phone = s.Phone; h.Email = s.Email; h.Address1 = s.Address1; h.Address2 = s.Address2;
                    h.City = s.City; h.State = s.State; h.PostalCode = s.PostalCode; h.Country = s.Country;
                }
                else
                {
                    var t = p.Typed;
                    h.SupplierName1 = t["SupplierName1"]; h.SupplierName2 = t["SupplierName2"]; h.ContactPerson = t["ContactPerson"]; h.Phone = t["Phone"]; h.Email = t["Email"]; h.Address1 = t["Address1"];
                    h.Address2 = t["Address2"]; h.City = t["City"]; h.State = t["State"]; h.PostalCode = t["PostalCode"]; h.Country = t["Country"];
                }
                var no = 0;
                foreach (var l in p.Lines)
                {
                    PurchaseLineBase line = draft ? new PurchaseLineDraft() : new PurchaseLine();
                    line.CompanyId = companyId; line.DocumentNo = last; line.DocumentLineNo = ++no; line.ItemNo = l.Item.Id; line.ItemName = l.Item.Name;
                    line.UOM = l.Uom; line.Quantity = l.Quantity; line.BaseUOM = l.Item.BaseUom; line.BaseQuantity = l.BaseQuantity;
                    if (line is PurchaseLine pl) ((PurchaseHeader)h).Lines.Add(pl); else ((PurchaseHeaderDraft)h).Lines.Add((PurchaseLineDraft)line);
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
