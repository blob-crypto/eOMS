using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.ViewModels;

/// <summary>Item Ledger report: tblItemLedger rows of the current company. Runs only once at least one filter is given.</summary>
public class ItemLedgerReportViewModel
{
    public record Row(long LedgerId, DateTime UpdatedOn, string EntryType, string DocumentNo, string DocumentLineNo, string RefDocumentNo,
        string ItemNo, string? ItemName, string LocationId, string BinCode, string LotNo, int Quantity, string UOM, DateTime ExpirationDate,
        string CustomerLotRef, string StoreId, string WebStoreId, string Remarks, string UpdatedBy);

    public Company Company { get; set; } = null!;
    public string? DocumentNo { get; set; }
    public string? ItemNo { get; set; }
    public string? LotNo { get; set; }
    public string? CustomerLotRef { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    /// <summary>False until a filter is given: the report is not run.</summary>
    public bool Ran { get; set; }
    public string? Error { get; set; }
    /// <summary>Signed total of Quantity over every row matching the filter (not just this page).</summary>
    public long NetQuantity { get; set; }
    public SortState Sort { get; set; } = null!;
    public List<Row> Items { get; set; } = new();
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
}

/// <summary>Item Ledger Inventory report: stock as at the end of a chosen day, rebuilt from tblItemLedger.</summary>
public class ItemLedgerInventoryViewModel
{
    /// <summary>One item / location / bin / lot / customer lot ref with its ledger total. A class (not a record) so EF can sort and page the grouped query.</summary>
    public class Row
    {
        public string ItemNo { get; set; } = "";
        public string LocationId { get; set; } = "";
        public string BinCode { get; set; } = "";
        public string LotNo { get; set; } = "";
        public long Quantity { get; set; }
        public DateTime ExpirationDate { get; set; }
        public string CustomerLotRef { get; set; } = "";
    }

    public Company Company { get; set; } = null!;
    public DateOnly? AsOf { get; set; }
    public string? Q { get; set; }
    public bool Ran => AsOf != null;
    /// <summary>Item names and base units for the rows on this page.</summary>
    public Dictionary<string, (string Name, string Uom)> ItemInfo { get; set; } = new();
    public long TotalQuantity { get; set; }
    public SortState Sort { get; set; } = null!;
    public List<Row> Items { get; set; } = new();
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
}

/// <summary>How one quantity of an Inventory Report row was obtained (measure = available, reserved, onhand, onorder or mrb).</summary>
public class InventoryDetailViewModel
{
    public record StockRow(string LocationId, string BinCode, string LotNo, string CustomerLotRef, DateTime ExpirationDate, DateTime UpdatedOn, string UpdatedBy, int Quantity);
    public record ReservedRow(string DocumentNo, int DocumentLineNo, string LocationId, string BinCode, string LotNo, string CustomerLotRef, DateTime UpdatedOn, string UpdatedBy, int Quantity);
    public record OrderRow(string DocumentNo, int DocumentLineNo, string LocationId, DateTime OrderDate, DateTime ExpectedDate, string? Supplier, int Quantity, string? UOM, int BaseQuantity);

    public Company Company { get; set; } = null!;
    public string Measure { get; set; } = "";
    public string ItemNo { get; set; } = "";
    public string ItemName { get; set; } = "";
    public string BaseUom { get; set; } = "";
    public string LocationId { get; set; } = "";
    /// <summary>The report's query string, so Back returns to the same filter, sort and page.</summary>
    public string Back { get; set; } = "";

    public bool ShowAvailable => Measure is "available" or "onhand";
    public bool ShowMrb => Measure == "mrb";
    public bool ShowStock => ShowAvailable || ShowMrb;
    public bool ShowReserved => Measure is "reserved" or "onhand";
    public bool ShowOnOrder => Measure == "onorder";

    public List<StockRow> Stock { get; set; } = new();
    /// <summary>Total of Stock: the records outside MRB locations (available), inside them (mrb) or both (onhand).</summary>
    public long StockTotal => Stock.Sum(r => (long)r.Quantity);
    public long Mrb => Stock.Where(r => r.LocationId.StartsWith("MRB", StringComparison.OrdinalIgnoreCase)).Sum(r => (long)r.Quantity);
    public long Available => StockTotal - Mrb;
    public List<ReservedRow> Reservations { get; set; } = new();
    public long Reserved => Reservations.Sum(r => (long)r.Quantity);
    public List<OrderRow> Orders { get; set; } = new();
    public long OnOrder => Orders.Sum(r => (long)r.BaseQuantity);
}

/// <summary>Sales Report: one row per sales order line of the current company with the order date in the chosen range (drafts not included).</summary>
public class SalesReportViewModel
{
    public record Row(DateTime OrderDate, string DocumentNo, string Status, string WebStoreId, string? Portal, string? ExternalDocumentNo,
        string MarketPlaceOrderId, string? Customer, string? Country, string LocalExport, int LineNo, string ItemNo, string? ItemName,
        int Quantity, string? UOM, int BaseQuantity, string? BaseUOM, decimal UnitPrice, decimal TotalPrice);

    public static readonly string[] Statuses = ["OPEN", "RELEASED", "COMPLETED"];

    public Company Company { get; set; } = null!;
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public string? WebStore { get; set; }
    public string? Status { get; set; }
    public List<string> WebStoreOptions { get; set; } = new();
    public string? Error { get; set; }
    /// <summary>Totals over every matching line (not just this page).</summary>
    public int OrderCount { get; set; }
    public int LineCount { get; set; }
    public long BaseQuantity { get; set; }
    public decimal Amount { get; set; }
    public SortState Sort { get; set; } = null!;
    public List<Row> Items { get; set; } = new();
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
}

/// <summary>Inventory Report: the stock of the current company now, free and reserved, and what is on order.</summary>
public class InventoryReportViewModel
{
    /// <summary>One item, over all its locations, bins and lots. A class (not a record) so EF can sort and page the grouped query.</summary>
    public class Row
    {
        public string ItemNo { get; set; } = "";
        /// <summary>Quantity in tblQuantityRemaining outside MRB locations.</summary>
        public long Available { get; set; }
        /// <summary>Quantity in tblQuantityReserved (released sales orders not yet posted).</summary>
        public long Reserved { get; set; }
        public long OnHand { get; set; }
        /// <summary>Base quantity on OPEN purchase order lines (not part of On hand).</summary>
        public long OnOrder { get; set; }
        /// <summary>Quantity in tblQuantityRemaining in MRB locations (part of On hand, not of Available).</summary>
        public long Mrb { get; set; }
    }

    public Company Company { get; set; } = null!;
    public string? Item { get; set; }
    public string? Location { get; set; }
    public List<string> LocationOptions { get; set; } = new();
    /// <summary>Item names and base units for the rows on this page.</summary>
    public Dictionary<string, (string Name, string Uom)> ItemInfo { get; set; } = new();
    /// <summary>Totals over every matching line (not just this page).</summary>
    public long TotalAvailable { get; set; }
    public long TotalReserved { get; set; }
    public long TotalOnOrder { get; set; }
    public long TotalMrb { get; set; }
    public SortState Sort { get; set; } = null!;
    public List<Row> Items { get; set; } = new();
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
}
