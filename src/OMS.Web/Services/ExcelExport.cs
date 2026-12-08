using ClosedXML.Excel;

namespace OMS.Web.Services;

/// <summary>Builds a one-sheet .xlsx of report rows: a title and "label: value" info lines on top, then a bold, frozen header row with an
/// autofilter, then one row per item. Dates and numbers are written as real Excel values (with <see cref="Column{T}.Format"/>).</summary>
public static class ExcelExport
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    /// <summary>Most rows one export may hold; above it the report asks for a narrower filter.</summary>
    public const int MaxRows = 100_000;

    public record Column<T>(string Header, Func<T, XLCellValue> Value, string? Format = null);

    public static byte[] Build<T>(string sheet, string title, IEnumerable<(string Label, string Value)> info, IReadOnlyList<Column<T>> columns, IEnumerable<T> rows)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet(sheet);
        ws.Cell(1, 1).Value = title;
        ws.Cell(1, 1).Style.Font.Bold = true; ws.Cell(1, 1).Style.Font.FontSize = 14;
        var r = 2;
        foreach (var (label, value) in info) { ws.Cell(r, 1).Value = label; ws.Cell(r, 1).Style.Font.Bold = true; ws.Cell(r, 2).Value = value; r++; }
        var head = r + 1;
        for (var c = 0; c < columns.Count; c++)
        {
            var cell = ws.Cell(head, c + 1);
            cell.Value = columns[c].Header;
            cell.Style.Font.Bold = true; cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#E9EEF6");
            if (columns[c].Format != null) ws.Column(c + 1).Style.NumberFormat.Format = columns[c].Format;
        }
        var row = head;
        foreach (var item in rows)
        {
            row++;
            for (var c = 0; c < columns.Count; c++) ws.Cell(row, c + 1).Value = columns[c].Value(item);
        }
        ws.Range(head, 1, Math.Max(row, head), columns.Count).SetAutoFilter();
        ws.SheetView.FreezeRows(head);
        ws.Columns(1, columns.Count).AdjustToContents(head, Math.Min(row, head + 500));   // sample the first rows only: fast on big sheets
        foreach (var col in ws.Columns(1, columns.Count)) if (col.Width > 60) col.Width = 60;
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>An empty cell for 1900-01-01 ("no date"), otherwise the date.</summary>
    public static XLCellValue Date(DateTime d) => d.Year <= 1900 ? Blank.Value : d;
}
