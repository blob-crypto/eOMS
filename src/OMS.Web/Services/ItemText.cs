namespace OMS.Web.Services;

/// <summary>The item description cut to the 200 characters of the ItemName snapshot columns on order lines.</summary>
public static class ItemText
{
    public static string Snapshot(string? description)
    {
        var t = (description ?? "").Trim();
        return t.Length <= 200 ? t : t[..200];
    }
}
