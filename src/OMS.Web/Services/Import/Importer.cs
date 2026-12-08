namespace OMS.Web.Services.Import;

/// <summary>The result of checking the rows of a file: one review line per row (with its errors), a short summary, problems that are not
/// about one row, and whatever the importer needs to save (only used when nothing has errors).</summary>
public class ImportCheck
{
    public List<ImportLine> Lines { get; } = new();
    public List<string> GeneralErrors { get; } = new();
    public string Summary { get; set; } = "";
    public object? Plan { get; set; }
    public bool HasErrors => GeneralErrors.Count > 0 || Lines.Any(l => l.Errors.Count > 0);
}

/// <summary>One import screen: its template columns, the review table, the rules (<see cref="CheckAsync"/>) and the save.
/// Driven by <see cref="ImportRunner"/>; every check and save is for one company (the current one).</summary>
public interface IImporter
{
    /// <summary>Page heading, e.g. "Import Ship-Tos".</summary>
    string Title { get; }
    /// <summary>Data-protection purpose of the reviewed rows carried between review and accept.</summary>
    string Purpose { get; }
    string TemplateFileName { get; }
    string SheetName { get; }
    int MaxRows { get; }
    IReadOnlyList<ImportColumn> Columns { get; }
    /// <summary>Review table columns: key in <see cref="ImportLine.Show"/>, heading, optional CSS class.</summary>
    IReadOnlyList<(string Key, string Header, string? Css)> ReviewColumns { get; }
    /// <summary>One paragraph explaining what is imported and the rules (plain text).</summary>
    string Help { get; }
    /// <summary>Text of the accept button, e.g. "Accept and import 3 order(s)".</summary>
    string AcceptLabel(ImportCheck check);
    Task<ImportCheck> CheckAsync(string companyId, List<ImportRaw> rows);
    /// <summary>Saves a check without errors. Returns the success message, or errors if the data changed since the check.</summary>
    Task<(string? Message, List<string> Errors)> SaveAsync(string companyId, string userId, ImportCheck check);
}
