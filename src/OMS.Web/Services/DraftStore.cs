using System.Text;

namespace OMS.Web.Services;

/// <summary>Unposted adjustments and transfers are not database records: each user's work in progress (per company and kind) is one JSON file under
/// {content root}/Drafts/{CompanyId}/, kept only until it is posted or discarded.</summary>
public class DraftStore(IWebHostEnvironment env)
{
    // IDs are hex-encoded so no company or user ID can ever form a path.
    private string PathFor(string companyId, string userId, string kind) =>
        Path.Combine(env.ContentRootPath, "Drafts", Convert.ToHexString(Encoding.UTF8.GetBytes(companyId)), Convert.ToHexString(Encoding.UTF8.GetBytes(userId)) + (kind.Length == 0 ? "" : "." + kind) + ".json");

    public async Task<string?> LoadAsync(string companyId, string userId, string kind = "")
    {
        var p = PathFor(companyId, userId, kind);
        return File.Exists(p) ? await File.ReadAllTextAsync(p) : null;
    }

    public async Task SaveAsync(string companyId, string userId, string json, string kind = "")
    {
        var p = PathFor(companyId, userId, kind);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        var tmp = p + "." + Guid.NewGuid().ToString("N") + ".tmp";
        await File.WriteAllTextAsync(tmp, json);
        File.Move(tmp, p, overwrite: true);
    }

    public void Delete(string companyId, string userId, string kind = "")
    {
        var p = PathFor(companyId, userId, kind);
        if (File.Exists(p)) File.Delete(p);
    }
}
