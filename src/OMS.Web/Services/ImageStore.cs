namespace OMS.Web.Services;

/// <summary>Item images live on disk under {content root}/Images/{CompanyId}/; tblItems.ImagePath holds the path relative to the content root
/// (forward slashes, e.g. "Images/IPSS/TESTA_20261206101500123.png"). Images are not under wwwroot: they are served only through Items/Image.</summary>
public class ImageStore(IWebHostEnvironment env)
{
    public const string FolderName = "Images";
    string ContentRoot => Path.GetFullPath(env.ContentRootPath);
    string ImagesRoot => Path.Combine(ContentRoot, FolderName);

    static readonly Dictionary<string, string> Extensions = new()
    { ["image/png"] = ".png", ["image/jpeg"] = ".jpg", ["image/gif"] = ".gif", ["image/webp"] = ".webp" };

    public static string? ContentTypeFor(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    { ".png" => "image/png", ".jpg" => "image/jpeg", ".gif" => "image/gif", ".webp" => "image/webp", _ => null };

    static bool IsSafeName(string s) => s.Length > 0 && s != "." && s != ".." && s.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    /// <summary>Writes the image to Images/{companyId}/ (creating the folders) and returns the relative path to store.</summary>
    public async Task<string> SaveAsync(string companyId, string itemId, byte[] data, string contentType)
    {
        if (!IsSafeName(companyId) || !IsSafeName(itemId) || !Extensions.TryGetValue(contentType, out var ext))
            throw new InvalidOperationException("Invalid image target.");
        var folder = Path.Combine(ImagesRoot, companyId);
        Directory.CreateDirectory(folder);
        var file = $"{itemId}_{DateTime.UtcNow:yyyyMMddHHmmssfff}{ext}";
        await File.WriteAllBytesAsync(Path.Combine(folder, file), data);
        return $"{FolderName}/{companyId}/{file}";
    }

    /// <summary>Physical path of a stored image, or null if the path is not a file directly inside Images/{companyId}/ or does not exist.</summary>
    public string? Resolve(string? relativePath, string companyId)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || !IsSafeName(companyId)) return null;
        var full = Path.GetFullPath(Path.Combine(ContentRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        var folder = Path.Combine(ImagesRoot, companyId) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(folder, StringComparison.OrdinalIgnoreCase) || full.IndexOf(Path.DirectorySeparatorChar, folder.Length) >= 0) return null;
        return File.Exists(full) ? full : null;
    }

    /// <summary>Deletes a stored image if it is a valid image path for the company; never throws.</summary>
    public void Delete(string? relativePath, string companyId)
    {
        try { if (Resolve(relativePath, companyId) is { } p) File.Delete(p); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
