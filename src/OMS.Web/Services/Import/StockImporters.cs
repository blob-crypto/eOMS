namespace OMS.Web.Services.Import;

/// <summary>What the adjustment and transfer imports share: each row is one line of a single document. Rows whose columns are filled in
/// correctly are checked by the real posting code in dry-run mode (<see cref="InventoryService"/>), so the stock rules, including several
/// rows on the same lot, are exactly those of posting by hand. Accept posts the document (all lines or none).</summary>
public abstract class StockImporter<TLine>(InventoryService inventory) : IImporter where TLine : class
{
    protected readonly InventoryService Inventory = inventory;
    public abstract string Title { get; }
    public abstract string Purpose { get; }
    public abstract string TemplateFileName { get; }
    public abstract string SheetName { get; }
    public int MaxRows => 500;   // the same limit as the screen
    public abstract IReadOnlyList<ImportColumn> Columns { get; }
    public abstract IReadOnlyList<(string Key, string Header, string? Css)> ReviewColumns { get; }
    public abstract string Help { get; }
    public string AcceptLabel(ImportCheck check) => $"Accept and post {(check.Plan as List<TLine>)?.Count ?? 0} line(s)";

    /// <summary>Reads one row into a line (errors go to <paramref name="errs"/>) and fills the review values.</summary>
    protected abstract TLine? Parse(ImportRaw r, List<string> errs, Dictionary<string, string> show);
    protected abstract Task<(string? DocumentNo, List<string> Errors)> PostAsync(string companyId, string userId, List<TLine> lines, bool dryRun, List<(int Line, string Message)>? byLine);
    protected abstract string Done(string documentNo, int lines);

    public async Task<ImportCheck> CheckAsync(string companyId, List<ImportRaw> rows)
    {
        var check = new ImportCheck();
        var errors = rows.ToDictionary(r => r.Row, _ => new List<string>());
        var show = rows.ToDictionary(r => r.Row, r => new Dictionary<string, string>(r.F));
        var parsed = new List<(ImportRaw Row, TLine Line)>();
        foreach (var r in rows)
            if (Parse(r, errors[r.Row], show[r.Row]) is { } line) parsed.Add((r, line));
        if (parsed.Count > 0)
        {
            var byLine = new List<(int Line, string Message)>();
            await PostAsync(companyId, "", parsed.Select(p => p.Line).ToList(), dryRun: true, byLine);
            foreach (var (n, message) in byLine) errors[parsed[n - 1].Row.Row].Add(char.ToUpper(message[0]) + message[1..]);
        }
        foreach (var r in rows) check.Lines.Add(new ImportLine(r.Row, show[r.Row], errors[r.Row]));
        check.Plan = parsed.Select(p => p.Line).ToList();
        check.Summary = $"{parsed.Count} line(s) in one document";
        return check;
    }

    public async Task<(string? Message, List<string> Errors)> SaveAsync(string companyId, string userId, ImportCheck check)
    {
        var lines = (List<TLine>)check.Plan!;
        var (documentNo, errors) = await PostAsync(companyId, userId, lines, dryRun: false, null);
        return documentNo != null ? (Done(documentNo, lines.Count), []) : (null, errors);
    }

    protected static int? Quantity(ImportRaw r, List<string> errs)
    {
        if (r["Quantity"].Length == 0) { errs.Add("Quantity is missing."); return null; }
        if (!ExcelImport.TryInt(r["Quantity"], out var q) || q < 1) { errs.Add("Quantity must be a whole number of at least 1 (in the item's base unit)."); return null; }
        return q;
    }

    protected static string Need(ImportRaw r, string key, string label, List<string> errs)
    {
        var v = r[key];
        if (v.Length == 0) errs.Add($"{label} is missing.");
        return v;   // the posting code matches IDs in any case
    }
}

/// <summary>Imports one inventory adjustment (ADJ-yy-nnnnnn): each row raises or lowers an existing stock row (item, location, bin, lot).
/// As on the screen, adjustments never create a lot, and a decrease cannot take more than is there.</summary>
public class AdjustmentImporter(InventoryService inventory) : StockImporter<AdjustmentLine>(inventory)
{
    public override string Title => "Import inventory adjustment";
    public override string Purpose => "OMS.Adjustments.Import";
    public override string TemplateFileName => "adjustment-import-template.xlsx";
    public override string SheetName => "Adjustment";
    public override string Help => "All rows are posted as one adjustment (ADJ-yy-nnnnnn). Each row raises or lowers the stock of an existing lot: item, location, bin, lot and customer lot ref must "
        + "already have stock (only the Adjustments screen can create a New Lot), and a decrease cannot take more than is there. Quantities are in the item's base unit. Your draft on the Adjustments screen is not changed.";

    public override IReadOnlyList<ImportColumn> Columns { get; } =
    [
        new("ItemNo", "Item No", "Required. An item of this company.", true, "item", "sku", "itemid"),
        new("LocationId", "Location", "Required. The location of the stock to adjust.", true, "location", "locationid"),
        new("BinCode", "Bin", "Required. The bin of the stock to adjust.", true, "bincode", "bin"),
        new("LotNo", "Lot No", "Required. The lot to adjust; it must already have stock there.", true, "lot", "lotno"),
        new("CustomerLotRef", "Customer Lot Ref", "The customer lot ref of that stock, if it has one (leave blank if it has none). Max 50 characters.", false, "lotref"),
        new("Type", "Type", "Required. Increase or Decrease (also + or -).", true, "direction", "adjustment"),
        new("Quantity", "Quantity", "Required. A whole number of at least 1, in the item's base unit.", true, "qty"),
        new("Remarks", "Remarks", "Optional. Max 50 characters.")
    ];

    public override IReadOnlyList<(string Key, string Header, string? Css)> ReviewColumns { get; } =
    [
        ("ItemNo", "Item No", "fw-semibold"), ("LocationId", "Location", null), ("BinCode", "Bin", null), ("LotNo", "Lot No", null), ("CustomerLotRef", "Customer Lot Ref", null),
        ("Type", "Type", null), ("Quantity", "Quantity", "text-end"), ("Remarks", "Remarks", null)
    ];

    protected override AdjustmentLine? Parse(ImportRaw r, List<string> errs, Dictionary<string, string> show)
    {
        var item = Need(r, "ItemNo", "Item No", errs);
        var location = Need(r, "LocationId", "Location", errs);
        var bin = Need(r, "BinCode", "Bin", errs);
        var lot = Need(r, "LotNo", "Lot No", errs);
        string? direction = r["Type"].Trim().ToLowerInvariant() switch
        {
            "increase" or "inc" or "+" or "positive" => "+",
            "decrease" or "dec" or "-" or "negative" => "-",
            _ => null
        };
        if (r["Type"].Length == 0) errs.Add("Type is missing.");
        else if (direction == null) errs.Add("Type must be Increase or Decrease.");
        else show["Type"] = direction == "+" ? "Increase" : "Decrease";
        var qty = Quantity(r, errs);
        if (r["Remarks"].Length > 50) errs.Add("Remarks are longer than 50 characters.");
        return errs.Count > 0 ? null : new AdjustmentLine { ItemNo = item, LocationId = location, BinCode = bin, LotNo = lot, CustomerLotRef = r["CustomerLotRef"], Direction = direction, Quantity = qty, Remarks = r["Remarks"] };
    }

    protected override Task<(string? DocumentNo, List<string> Errors)> PostAsync(string companyId, string userId, List<AdjustmentLine> lines, bool dryRun, List<(int Line, string Message)>? byLine) =>
        Inventory.PostAdjustmentAsync(companyId, userId, lines, dryRun, byLine);

    protected override string Done(string documentNo, int lines) => $"Adjustment {documentNo} posted from Excel ({lines} line{(lines == 1 ? "" : "s")}).";
}

/// <summary>Imports one inventory transfer (TRF-yy-nnnnnn): each row moves stock of one lot from a location/bin to another bin
/// (any bin, active or not, of a location of the company's stores), as on the Transfers screen.</summary>
public class TransferImporter(InventoryService inventory) : StockImporter<TransferLine>(inventory)
{
    public override string Title => "Import inventory transfer";
    public override string Purpose => "OMS.Transfers.Import";
    public override string TemplateFileName => "transfer-import-template.xlsx";
    public override string SheetName => "Transfer";
    public override string Help => "All rows are posted as one transfer (TRF-yy-nnnnnn). Each row moves stock of one lot from a location and bin that has it to another bin "
        + "(any bin of a location of this company's stores); the lot stays the same. Quantities are in the item's base unit. Your draft on the Transfers screen is not changed.";

    public override IReadOnlyList<ImportColumn> Columns { get; } =
    [
        new("ItemNo", "Item No", "Required. An item of this company.", true, "item", "sku", "itemid"),
        new("LocationId", "From Location", "Required. Where the stock is now.", true, "fromlocationid"),
        new("BinCode", "From Bin", "Required. The bin the stock is in now.", true, "frombincode"),
        new("LotNo", "Lot No", "Required. The lot to move; it must have enough stock in the From bin.", true, "lot", "lotno"),
        new("CustomerLotRef", "Customer Lot Ref", "The customer lot ref of that stock, if it has one (leave blank if it has none). Max 50 characters.", false, "lotref"),
        new("ToLocationId", "To Location", "Required. A location of this company's stores.", true, "tolocationid"),
        new("ToBinCode", "To Bin", "Required. A bin of the To location (active or not). Must differ from the From bin.", true, "tobincode"),
        new("Quantity", "Quantity", "Required. A whole number of at least 1, in the item's base unit.", true, "qty"),
        new("Remarks", "Remarks", "Optional. Max 50 characters.")
    ];

    public override IReadOnlyList<(string Key, string Header, string? Css)> ReviewColumns { get; } =
    [
        ("ItemNo", "Item No", "fw-semibold"), ("LocationId", "From Location", null), ("BinCode", "From Bin", null), ("LotNo", "Lot No", null), ("CustomerLotRef", "Customer Lot Ref", null),
        ("ToLocationId", "To Location", null), ("ToBinCode", "To Bin", null), ("Quantity", "Quantity", "text-end"), ("Remarks", "Remarks", null)
    ];

    protected override TransferLine? Parse(ImportRaw r, List<string> errs, Dictionary<string, string> show)
    {
        var item = Need(r, "ItemNo", "Item No", errs);
        var from = Need(r, "LocationId", "From location", errs);
        var fromBin = Need(r, "BinCode", "From bin", errs);
        var lot = Need(r, "LotNo", "Lot No", errs);
        var to = Need(r, "ToLocationId", "To location", errs);
        var toBin = Need(r, "ToBinCode", "To bin", errs);
        var qty = Quantity(r, errs);
        if (r["Remarks"].Length > 50) errs.Add("Remarks are longer than 50 characters.");
        return errs.Count > 0 ? null : new TransferLine { ItemNo = item, LocationId = from, BinCode = fromBin, LotNo = lot, CustomerLotRef = r["CustomerLotRef"], ToLocationId = to, ToBinCode = toBin, Quantity = qty, Remarks = r["Remarks"] };
    }

    protected override Task<(string? DocumentNo, List<string> Errors)> PostAsync(string companyId, string userId, List<TransferLine> lines, bool dryRun, List<(int Line, string Message)>? byLine) =>
        Inventory.PostTransferAsync(companyId, userId, lines, dryRun, byLine);

    protected override string Done(string documentNo, int lines) => $"Transfer {documentNo} posted from Excel ({lines} line{(lines == 1 ? "" : "s")}).";
}
