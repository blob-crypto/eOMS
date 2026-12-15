namespace OMS.Web.Services;

/// <summary>Lays a <see cref="Picklist"/> out as a PDF: first the summary of everything to pick (own page or pages), then every order
/// on a new page, every order line with its own table of lots with a ticked box on the lots to pick.</summary>
public static class PicklistPdf
{
    private const float Left = 28, Right = SimplePdf.PageWidth - 28, Bottom = SimplePdf.PageHeight - 30, Size = 8, RowStep = 9.5f;

    private static readonly (string Title, float Width, bool Number)[] Columns =
    [
        ("Pick", 26, false), ("Location", 54, false), ("Bin", 76, false), ("Lot No", 84, false), ("Expiry", 56, false),
        ("Customer lot ref", 145, false), ("Pick qty", 44, true), ("Available", 54, true)
    ];

    public static byte[] Build(Picklist list, string companyName, string footer)
    {
        var pdf = new SimplePdf();
        Summary(pdf, list, companyName);
        foreach (var o in list.Orders)
        {
            var h = o.Order;
            var y = OrderHeading(pdf, companyName, o, false);
            foreach (var l in o.Lines)
            {
                var line = l.Line;
                var title = pdf.Wrap($"Line {line.DocumentLineNo}: {line.ItemNo}  {line.ItemName}", Right - Left, 9, true);
                var detail = $"Order qty {line.Quantity} {line.UOM}" + (line.UOM == line.BaseUOM ? "" : $" = {line.BaseQuantity} {line.BaseUOM}")
                    + $"   |   Lot quantities in {line.BaseUOM}" + (l.Barcode == "" ? "" : $"   |   Barcode {l.Barcode}");

                // The line's title, column headings and first lot stay together.
                if (y + title.Count * 11 + 50 > Bottom) y = OrderHeading(pdf, companyName, o, true);
                y = LineHeading(pdf, title, detail, y);
                foreach (var lot in l.Lots)
                {
                    string[] cells =
                    [
                        "", lot.LocationId, lot.BinCode, lot.LotNo, lot.ExpirationDate.Year <= 1900 ? "" : lot.ExpirationDate.ToString("d MMM yyyy"),
                        lot.CustomerLotRef, lot.Pick ? lot.PickQty.ToString("N0") : "", lot.AvailableQty.ToString("N0")
                    ];
                    var wrapped = cells.Select((c, i) => pdf.Wrap(c, Columns[i].Width - 6, Size, lot.Pick)).ToArray();
                    var height = wrapped.Max(w => w.Count) * RowStep + 4;
                    if (y + height > Bottom) y = LineHeading(pdf, title, detail + "   (continued)", OrderHeading(pdf, companyName, o, true));

                    if (lot.Pick) pdf.Fill(Left, y, Right - Left, height, 0.92f);
                    Tick(pdf, Left + 8, y + 2.5f, lot.Pick);
                    Cells(pdf, Columns, wrapped, y, lot.Pick);
                    y += height;
                    pdf.Line(Left, y, Right, y, 0.4f, 0.75f);
                }
                if (l.Lots.Count == 0) { pdf.Text(Left + 3, y + 9, "No lots found.", Size); y += 14; }
                y += 10;
            }
        }
        return pdf.Save(footer);
    }

    private static readonly (string Title, float Width, bool Number)[] SummaryColumns =
    [
        ("Location", 44, false), ("Bin", 56, false), ("Item", 108, false), ("Lot No", 72, false), ("Expiry", 52, false),
        ("Cust. lot ref", 62, false), ("Pick qty", 34, true), ("UOM", 27, false), ("Orders (qty)", 84, false)
    ];

    private static void Summary(SimplePdf pdf, Picklist list, string companyName)
    {
        var y = Heading(false);
        foreach (var t in list.Totals())
        {
            string[] cells =
            [
                t.LocationId, t.BinCode, $"{t.ItemNo}  {t.ItemName}", t.LotNo, t.ExpirationDate.Year <= 1900 ? "" : t.ExpirationDate.ToString("d MMM yyyy"),
                t.CustomerLotRef, t.Quantity.ToString("N0"), t.Uom, ""
            ];
            var wrapped = cells.Select((c, i) => pdf.Wrap(c, SummaryColumns[i].Width - 6, Size)).ToArray();
            // One line per order; a row too tall for what is left of the page goes on over the next one.
            var orders = t.Orders.Select(o => $"{o.DocumentNo} ({o.Quantity:N0})").ToList();
            var first = true;
            while (first || orders.Count > 0)
            {
                var needed = first ? Math.Max(wrapped.Max(w => w.Count), Math.Min(orders.Count, 3)) : Math.Min(orders.Count, 3);
                if (y + needed * RowStep + 4 > Bottom) y = Heading(true);
                var room = Math.Max(needed, (int)((Bottom - y - 4) / RowStep));
                var part = orders.Take(room).ToList();
                orders.RemoveRange(0, part.Count);
                wrapped[^1] = part;
                var height = Math.Max(wrapped.Max(w => w.Count), 1) * RowStep + 4;
                Cells(pdf, SummaryColumns, wrapped, y, false);
                y += height;
                pdf.Line(Left, y, Right, y, 0.4f, 0.75f);
                // What is carried over repeats where and what to pick, without the quantity.
                wrapped[6] = [""];
                first = false;
            }
        }

        float Heading(bool continued)
        {
            pdf.NewPage();
            pdf.Text(Left, 40, "Picklist summary" + (continued ? " (continued)" : ""), 13, true);
            pdf.TextRight(Right, 40, companyName, 9, true);
            var top = 54f;
            var numbers = $"{list.Orders.Count} order{(list.Orders.Count == 1 ? "" : "s")}: {string.Join(", ", list.Orders.Select(o => o.Order.DocumentNo))}";
            // The full list of orders once; the following pages keep the space for rows.
            if (!continued)
                foreach (var part in pdf.Wrap(numbers, Right - Left, Size)) { pdf.Text(Left, top, part, Size); top += 10; }
            pdf.Line(Left, top - 4, Right, top - 4, 1, 0);
            return TableHeading(pdf, SummaryColumns, top + 6);
        }
    }

    private static float TableHeading(SimplePdf pdf, (string Title, float Width, bool Number)[] columns, float y)
    {
        pdf.Fill(Left, y, Right - Left, 13, 0.84f);
        var x = Left;
        foreach (var (name, width, number) in columns)
        {
            if (number) pdf.TextRight(x + width - 3, y + 9, name, Size, true);
            else pdf.Text(x + 3, y + 9, name, Size, true);
            x += width;
        }
        return y + 13;
    }

    /// <summary>The text of one table row, a list of lines per column.</summary>
    private static void Cells(SimplePdf pdf, (string Title, float Width, bool Number)[] columns, List<string>[] cells, float y, bool bold)
    {
        var x = Left;
        for (var i = 0; i < columns.Length; i++)
        {
            for (var n = 0; n < cells[i].Count; n++)
            {
                var baseline = y + 9 + n * RowStep;
                if (columns[i].Number) pdf.TextRight(x + columns[i].Width - 3, baseline, cells[i][n], Size, bold);
                else pdf.Text(x + 3, baseline, cells[i][n], Size, bold);
            }
            x += columns[i].Width;
        }
    }

    private static float OrderHeading(SimplePdf pdf, string companyName, PickOrder o, bool continued)
    {
        var h = o.Order;
        pdf.NewPage();
        pdf.Text(Left, 40, $"Picklist  {h.DocumentNo}" + (continued ? " (continued)" : ""), 13, true);
        pdf.TextRight(Right, 40, companyName, 9, true);
        var y = 54f;
        string[] info =
        [
            $"Order date: {h.OrderDate:d MMM yyyy}     Web store: {h.WebStoreId}     Location: {h.LocationId}     External Document No: {h.ExternalDocumentNo}",
            $"Customer: {h.CustomerName1} {h.CustomerName2}     Country: {h.Country}",
            $"Carrier: {h.CarrierName}     Package Tracking No: {h.PackageTrackingNo}"
        ];
        foreach (var text in info)
            foreach (var part in pdf.Wrap(text, Right - Left, Size)) { pdf.Text(Left, y, part, Size); y += 10; }
        pdf.Line(Left, y - 4, Right, y - 4, 1, 0);
        return y + 6;
    }

    private static float LineHeading(SimplePdf pdf, List<string> title, string detail, float y)
    {
        foreach (var part in title) { pdf.Text(Left, y + 7, part, 9, true); y += 11; }
        pdf.Text(Left, y + 6, detail, Size);
        y += 10;
        return TableHeading(pdf, Columns, y);
    }

    private static void Tick(SimplePdf pdf, float x, float y, bool ticked)
    {
        pdf.Box(x, y, 8, 8);
        if (!ticked) return;
        pdf.Line(x + 1.6f, y + 4, x + 3.4f, y + 6.2f, 1.3f, 0);
        pdf.Line(x + 3.4f, y + 6.2f, x + 6.7f, y + 1.6f, 1.3f, 0);
    }
}
