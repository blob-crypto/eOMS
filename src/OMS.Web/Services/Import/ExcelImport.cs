using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace OMS.Web.Services.Import;

/// <summary>One column of an import template: key, header text, the note shown on the header, whether the column must be present,
/// and other accepted header spellings (compared letters and digits only, lower case; the header and key are always accepted).</summary>
public record ImportColumn(string Key, string Header, string Note, bool Required = false, params string[] Aliases);

/// <summary>A data row as read from the file: its sheet row number and the text of each column (by key, "" when the column is absent).</summary>
public record ImportRaw(int Row, Dictionary<string, string> F)
{
    public string this[string key] => F.TryGetValue(key, out var v) ? v : "";
}

/// <summary>A row of the review table: the values to show (by key) and what is wrong with it (empty = OK).</summary>
public record ImportLine(int Row, Dictionary<string, string> Show, List<string> Errors);

/// <summary>Reading import files and building their templates (ClosedXML), shared by every import screen.</summary>
public static partial class ExcelImport
{
    public const long MaxBytes = 2 * 1024 * 1024;
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    /// <summary>Password of the templates' locked header row (as on the Items and Bins templates).</summary>
    private const string SheetPassword = "ipsoft!";

    [GeneratedRegex("[^a-z0-9]")] private static partial Regex NonAlnum();
    public static string Norm(string s) => NonAlnum().Replace(s.ToLowerInvariant(), "");

    /// <summary>A template: one locked, bold header row with a note on each header; the data area stays editable.</summary>
    public static byte[] Template(string sheet, IReadOnlyList<ImportColumn> cols)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet(sheet);
        for (var i = 0; i < cols.Count; i++)
        {
            var c = ws.Cell(1, i + 1);
            c.Value = cols[i].Header; c.Style.Font.Bold = true;
            c.CreateComment().AddText(cols[i].Note);
            ws.Column(i + 1).Width = Math.Max(14, cols[i].Header.Length + 4);
            ws.Column(i + 1).Style.Protection.Locked = false;
        }
        for (var i = 1; i <= cols.Count; i++) ws.Cell(1, i).Style.Protection.Locked = true;
        ws.Protect(SheetPassword);
        using var ms = new MemoryStream(); wb.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>Reads the first sheet: headers in row 1 (matched to the columns), data below; blank rows are skipped.
    /// Dates come back as yyyy-MM-dd and numbers in invariant form, whatever their cell format. Returns the rows or a file-level error.</summary>
    public static async Task<(List<ImportRaw>? Rows, string? Error)> ReadAsync(IFormFile? file, IReadOnlyList<ImportColumn> cols, int maxRows)
    {
        if (file == null || file.Length == 0) return (null, "Choose an Excel (.xlsx) file.");
        if (file.Length > MaxBytes) return (null, "The file is larger than 2 MB.");
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) return (null, "Only .xlsx files are supported.");
        var rows = new List<ImportRaw>();
        try
        {
            await using var s = file.OpenReadStream();
            using var wb = new XLWorkbook(s);
            var ws = wb.Worksheets.First();
            var last = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
            var map = new Dictionary<string, int>();   // column key -> column number
            for (var c = 1; c <= last; c++)
            {
                var h = Norm(ws.Cell(1, c).GetFormattedString());
                var col = cols.FirstOrDefault(x => Norm(x.Header) == h || Norm(x.Key) == h || x.Aliases.Contains(h));
                if (col != null && !map.ContainsKey(col.Key)) map[col.Key] = c;
            }
            var missing = cols.Where(c => c.Required && !map.ContainsKey(c.Key)).Select(c => $"'{c.Header}'").ToList();
            if (missing.Count > 0) return (null, $"The first row must contain the headers {string.Join(", ", missing)}. Use the template.");
            var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
            for (var r = 2; r <= lastRow; r++)
            {
                var f = cols.ToDictionary(x => x.Key, x => map.TryGetValue(x.Key, out var c) ? Text(ws.Cell(r, c)) : "");
                if (f.Values.All(v => v.Length == 0)) continue;
                rows.Add(new ImportRaw(r, f));
                if (rows.Count > maxRows) return (null, $"The file has more than {maxRows} rows. Split it into smaller files.");
            }
        }
        catch (Exception) { return (null, "The file could not be read as an Excel workbook."); }
        return rows.Count == 0 ? (null, "The file has no data rows below the header.") : (rows, null);
    }

    private static string Text(IXLCell cell) => cell.DataType switch
    {
        XLDataType.DateTime => cell.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        XLDataType.Number => cell.GetDouble().ToString(CultureInfo.InvariantCulture),
        _ => cell.GetFormattedString().Trim()
    };

    // ---- value parsing shared by the importers ----

    /// <summary>Yes/No (also Y/N, True/False, 1/0); blank gives <paramref name="blank"/>; anything else null.</summary>
    public static bool? YesNo(string s, bool blank) => s.Trim().ToLowerInvariant() switch
    {
        "" => blank,
        "yes" or "y" or "true" or "1" => true,
        "no" or "n" or "false" or "0" => false,
        _ => null
    };

    private static readonly string[] DateFormats = ["yyyy-MM-dd", "d/M/yyyy", "d-M-yyyy", "d.M.yyyy", "d MMM yyyy", "d-MMM-yyyy", "d MMMM yyyy", "yyyy/M/d"];

    /// <summary>A date as written in the file: a real Excel date, or text such as 2026-12-31, 31/12/2026 or 31 Dec 2026 (day first).</summary>
    public static bool TryDate(string s, out DateTime date) =>
        DateTime.TryParseExact(s.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date) && date.Year > 1900;

    /// <summary>A whole number (commas allowed; "12.0" is fine, "12.5" is not).</summary>
    public static bool TryInt(string s, out int value)
    {
        value = 0;
        if (!decimal.TryParse(s.Trim().Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) || d != decimal.Truncate(d)
            || d < int.MinValue || d > int.MaxValue) return false;
        value = (int)d;
        return true;
    }

    public static bool TryDecimal(string s, out decimal value) =>
        decimal.TryParse(s.Trim().Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out value);
}
