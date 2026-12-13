using System.Globalization;
using System.Text;

namespace OMS.Web.Services;

/// <summary>A very small PDF writer: A4 landscape pages with Helvetica text, lines and grey fills; no library and no fonts to install.
/// Positions are in points from the top left. Only Western European characters can be shown (the built-in PDF fonts); others print as "?".</summary>
public class SimplePdf
{
    public const float PageWidth = 842, PageHeight = 595;

    private readonly List<StringBuilder> pages = new();
    private StringBuilder page = null!;

    public void NewPage() => pages.Add(page = new StringBuilder());

    public void Text(float x, float y, string text, float size, bool bold = false) =>
        page.Append($"BT /{(bold ? "F2" : "F1")} {N(size)} Tf {N(x)} {N(PageHeight - y)} Td ({Escape(Clean(text))}) Tj ET\n");

    public void TextRight(float right, float y, string text, float size, bool bold = false) => Text(right - Measure(text, size, bold), y, text, size, bold);

    public void Line(float x1, float y1, float x2, float y2, float width = 0.5f, float grey = 0.6f) =>
        page.Append($"{N(width)} w {N(grey)} G {N(x1)} {N(PageHeight - y1)} m {N(x2)} {N(PageHeight - y2)} l S\n");

    public void Box(float x, float y, float w, float h) => page.Append($"0.8 w 0 G {N(x)} {N(PageHeight - y - h)} {N(w)} {N(h)} re S\n");

    public void Fill(float x, float y, float w, float h, float grey) => page.Append($"{N(grey)} g {N(x)} {N(PageHeight - y - h)} {N(w)} {N(h)} re f 0 g\n");

    public float Measure(string text, float size, bool bold = false)
    {
        var widths = bold ? Bold : Regular;
        return Clean(text).Sum(c => c - 32 is var i && i >= 0 && i < widths.Length ? widths[i] : 556) * size / 1000f;
    }

    /// <summary>The text cut into pieces no wider than maxWidth (at a space where there is one), so nothing is left out.</summary>
    public List<string> Wrap(string text, float maxWidth, float size, bool bold = false)
    {
        var lines = new List<string>();
        var rest = Clean(text);
        while (rest.Length > 1 && Measure(rest, size, bold) > maxWidth)
        {
            var n = rest.Length - 1;
            while (n > 1 && Measure(rest[..n], size, bold) > maxWidth) n--;
            var space = rest.LastIndexOf(' ', n);
            if (space > 0) n = space;
            lines.Add(rest[..n]);
            rest = rest[n..].TrimStart();
        }
        lines.Add(rest);
        return lines;
    }

    /// <summary>The finished file. Every page gets the left footer and "Page x of y".</summary>
    public byte[] Save(string footer)
    {
        if (pages.Count == 0) NewPage();
        for (var i = 0; i < pages.Count; i++)
        {
            page = pages[i];
            Text(36, PageHeight - 20, footer, 8);
            TextRight(PageWidth - 36, PageHeight - 20, $"Page {i + 1} of {pages.Count}", 8);
        }

        // Objects: 1 catalog, 2 page tree, 3 and 4 fonts, then a page and its content stream for every page.
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            $"<< /Type /Pages /Count {pages.Count} /Kids [{string.Join(' ', pages.Select((_, i) => $"{5 + i * 2} 0 R"))}] >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>"
        };
        for (var i = 0; i < pages.Count; i++)
        {
            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {N(PageWidth)} {N(PageHeight)}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {6 + i * 2} 0 R >>");
            var content = pages[i].ToString();
            objects.Add($"<< /Length {content.Length} >>\nstream\n{content}\nendstream");
        }

        // Every character is one byte (Latin-1), so string lengths are file offsets.
        var file = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(file.Length);
            file.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var xref = file.Length;
        file.Append($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) file.Append($"{o:0000000000} 00000 n \n");
        file.Append($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.Latin1.GetBytes(file.ToString());
    }

    private static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

    private static string Clean(string s) => new((s ?? "").Select(c => c switch
    {
        '‘' or '’' => '\'',
        '“' or '”' => '"',
        '–' or '—' => '-',
        _ when char.IsWhiteSpace(c) => ' ',
        _ when c is >= ' ' and <= '~' or >= (char)160 and <= (char)255 => c,
        _ => '?'
    }).ToArray());

    // Widths of the printable ASCII characters (space to ~) of the two fonts, in 1/1000 of the size.
    private static readonly int[] Regular =
    [
        278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556, 1015,
        667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778, 667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611,
        278, 278, 278, 469, 556, 333,
        556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556, 556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500,
        334, 260, 334, 584
    ];
    private static readonly int[] Bold =
    [
        278, 333, 474, 556, 556, 889, 722, 238, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 333, 333, 584, 584, 584, 611, 975,
        722, 722, 722, 722, 667, 611, 778, 722, 278, 556, 722, 611, 833, 722, 778, 667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611,
        333, 278, 333, 584, 556, 333,
        556, 611, 556, 611, 556, 333, 611, 611, 278, 278, 556, 278, 889, 611, 611, 611, 611, 389, 556, 333, 611, 556, 778, 556, 556, 500,
        389, 280, 389, 584
    ];
}
