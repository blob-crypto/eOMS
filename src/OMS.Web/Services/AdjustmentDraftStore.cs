using System.Text;

namespace OMS.Web.Services;

/// <summary>Unposted inventory adjustments are not database records: each user's work in progress (per company) is one JSON file under
/// {content root}/Drafts/{CompanyId}/, kept only until it is posted or discarded.</summary>
public class AdjustmentDraftStore(IWebHostEnvironment env)
{
    // IDs are hex-encoded so no company or user ID can ever form a path.
    private string PathFor(string companyId, string userId) =>
        Path.Combine(env.ContentRootPath, "Drafts", Convert.ToHexString(Encoding.UTF8.GetBytes(companyId)), Convert.ToHexString(Encoding.UTF8.GetBytes(userId)) + ".json");

    public async Task<string?> LoadAsync(string companyId, string userId)
    {
        var p = PathFor(companyId, userId);
        return File.Exists(p) ? await File.ReadAllTextAsync(p) : null;
    }

    public async Task SaveAsync(string companyId, string userId, string json)
    {
        var p = PathFor(companyId, userId);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        var tmp = p + "." + Guid.NewGuid().ToString("N") + ".tmp";
        await File.WriteAllTextAsync(tmp, json);
        File.Move(tmp, p, overwrite: true);
    }

    public void Delete(string companyId, string userId)
    {
        var p = PathFor(companyId, userId);
        if (File.Exists(p)) File.Delete(p);
    }
}
