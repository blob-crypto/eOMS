using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.ViewModels;

/// <summary>Item Ledger report: tblItemLedger rows of the current company. Runs only once at least one filter is given.</summary>
public class ItemLedgerReportViewModel
{
    public record Row(long LedgerId, DateTime UpdatedOn, string EntryType, string DocumentNo, string DocumentLineNo, string RefDocumentNo,
        string ItemId, string? ItemName, string LocationId, string BinCode, string LotNo, int Quantity, string UOM, DateTime ExpirationDate,
        string CustomerLotRef, string StoreId, string WebStoreId, string Remarks, string UpdatedBy);

    public Company Company { get; set; } = null!;
    public string? DocumentNo { get; set; }
    public string? ItemId { get; set; }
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
        public string ItemId { get; set; } = "";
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

/// <summary>Sales Report: one row per sales order line of the current company with the order date in the chosen range (drafts not included).</summary>
public class SalesReportViewModel
{
    public record Row(DateTime OrderDate, string DocumentNo, string Status, string WebStoreId, string? Portal, string? ExternalDocumentNo,
        string MarketPlaceOrderId, string? Customer, string? Country, string LocalExport, int LineNo, string ItemId, string? ItemName,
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
