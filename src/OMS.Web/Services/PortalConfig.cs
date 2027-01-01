using System.Data;
using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services;

public enum ConfigKind { Text, LongText, DateTime, Status, Switch, Number }

/// <summary>One column of a marketplace configuration table. Every column the screen lists is shown and editable, keys and secrets included.</summary>
public sealed record ConfigField(string Column, string Label, ConfigKind Kind = ConfigKind.Text, int MaxLength = 50);

/// <summary>
/// The marketplace configuration tables (tblConfig*; the user's own tables, not in the EF model, one row per WebStoreId) as the
/// Web Stores config screen edits them. Table and column names come only from this list; every value is a SQL parameter.
/// </summary>
public static class PortalConfig
{
    public sealed record Portal(string Name, string Table, ConfigField[] Fields);

    private static readonly DateTime None = new(1900, 1, 1);

    private static ConfigField Host => new("HostURL", "Host URL", ConfigKind.Text, 100);
    private static ConfigField State => new("Status", "Status", ConfigKind.Status);
    private static ConfigField ApiInfo => new("APIInfo", "API info", ConfigKind.LongText, 3000);
    private static ConfigField Text(string column, string label, int max = 50) => new(column, label, ConfigKind.Text, max);
    private static ConfigField Date(string column, string label) => new(column, label, ConfigKind.DateTime);

    private static readonly Portal[] All =
    [
        new(WebStorePortals.Lazada, "tblConfigLazada",
        [
            State, Host, Text("AppKey", "App key", 50), Text("AppSecret", "App secret", 300), Text("SellerID", "Seller ID"), Text("ShortCode", "Short code"),
            Text("AccessToken", "Access token", 300), Date("AccessTokenExpiry", "Access token expiry"), Text("RefreshToken", "Refresh token", 300), Date("RefreshTokenExpiry", "Refresh token expiry"),
            new("IsAutoSplit", "Auto split", ConfigKind.Switch), new("IsAutoRTS", "Auto RTS", ConfigKind.Switch), ApiInfo
        ]),
        new(WebStorePortals.Shopee, "tblConfigShopee",
        [
            State, Host, Text("RedirectURL", "Redirect URL", 300), Text("PartnerId", "Partner ID"),Text("PartnerSecret", "Partner secret", 300), Text("ShopId", "Shop ID"),
            Text("AccessToken", "Access token", 300), Date("AccessTokenExpiry", "Access token expiry"), Text("RefreshToken", "Refresh token", 300), Date("RefreshTokenExpiry", "Refresh token expiry"), ApiInfo
        ]),
        new(WebStorePortals.Shopify, "tblConfigShopify",
        [
            State, Host, Text("ShopId", "Shop ID"), Text("PassCode", "Access token (pass code)", 300), Text("WebHookClientSecret", "Webhook client secret", 300),
            Text("FulfillmentLocationID", "Fulfillment location ID"), ApiInfo
        ]),
        new(WebStorePortals.WooCommerce, "tblConfigWooCommerce",
        [
            State, Host, Text("APIUserID", "API user ID (consumer key)", 50), Text("APIPassword", "API password (consumer secret)", 50), ApiInfo
        ]),
        new(WebStorePortals.Zalora, "tblConfigZalora",
        [
            State, Host, Text("ApplicationId", "Application ID"), Text("ApplicationSecret", "Application secret", 50), Text("AccessToken", "Access token", 1500), ApiInfo
        ]),
        new(WebStorePortals.TikTok, "tblConfigTikTok",
        [
            State, Host, Text("AppKey", "App key", 50), Text("AppSecret", "App secret", 50), Text("ShopId", "Shop ID"), Text("ShopCipher", "Shop cipher", 50),
            Text("ShopCode", "Shop code"), Text("ShopName", "Shop name"), Text("Version", "Version"),
            Text("AccessToken", "Access token", 300), Date("AccessTokenExpiry", "Access token expiry"), Text("RefreshToken", "Refresh token", 300), Date("RefreshTokenExpiry", "Refresh token expiry"), ApiInfo
        ])
    ];

    /// <summary>The configuration of a portal, or null for OFFLINE and unknown portals.</summary>
    public static Portal? For(string? portal) => All.FirstOrDefault(p => p.Name == portal);

    /// <summary>The configuration Status of each of the company's web stores, read from the table of the store's current portal.</summary>
    public static async Task<Dictionary<string, string>> StatusesAsync(AppDbContext db, string companyId)
    {
        var sql = string.Join(" UNION ALL ", All.Select(p =>
            $"SELECT c.WebStoreId, c.Status FROM dbo.{p.Table} c JOIN dbo.tblCompanyWebStore w ON w.WebStoreId = c.WebStoreId AND w.Portal = N'{p.Name}' WHERE w.CompanyId = @cid"));
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        await db.Database.OpenConnectionAsync();
        try
        {
            await using var cmd = Command(db, sql, ("@cid", companyId));
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) result[r.GetString(0)] = r.GetString(1);
            return result;
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }

    /// <summary>One row as the text the screen shows, or null when there is none.</summary>
    public static async Task<Dictionary<string, string>?> ReadAsync(AppDbContext db, Portal portal, string webStoreId)
    {
        var columns = string.Join(", ", portal.Fields.Select(f => $"[{f.Column}]"));
        await db.Database.OpenConnectionAsync();
        try
        {
            await using var cmd = Command(db, $"SELECT {columns} FROM dbo.{portal.Table} WHERE WebStoreId = @id", ("@id", webStoreId));
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return null;
            var values = new Dictionary<string, string>();
            foreach (var f in portal.Fields)
            {
                var v = r[f.Column];
                if (f.Kind == ConfigKind.DateTime) values[f.Column] = v is DateTime d && d > None ? d.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) : "";
                else if (f.Kind == ConfigKind.Switch) values[f.Column] = v is true ? "true" : "";
                else values[f.Column] = v as string ?? "";
            }
            return values;
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }

    /// <summary>Checks the posted values and returns what to write.</summary>
    public static (List<(ConfigField Field, object Value)> Changes, List<string> Errors) Parse(Portal portal, IReadOnlyDictionary<string, string> posted)
    {
        var changes = new List<(ConfigField, object)>();
        var errors = new List<string>();
        foreach (var f in portal.Fields)
        {
            var v = (posted.GetValueOrDefault(f.Column) ?? "").Trim();
            switch (f.Kind)
            {
                case ConfigKind.Switch:
                    changes.Add((f, v == "true"));
                    break;
                case ConfigKind.DateTime:
                    if (v == "") changes.Add((f, None));
                    else if (System.DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) && d.Year >= 1900) changes.Add((f, d));
                    else errors.Add($"{f.Label} is not a valid date and time.");
                    break;
                case ConfigKind.Status:
                    if (v is "ONLINE" or "OFFLINE") changes.Add((f, v));
                    else errors.Add("Choose ONLINE or OFFLINE.");
                    break;
                default:
                    if (v.Length > f.MaxLength) errors.Add($"{f.Label} is longer than {f.MaxLength} characters.");
                    else if (f.Column == "HostURL" && v != "" && !(Uri.TryCreate(v, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps))
                        errors.Add("Host URL must be a full https:// address.");
                    else changes.Add((f, v));
                    break;
            }
        }
        return (changes, errors);
    }

    /// <summary>Removes the web store's rows from every configuration table (not only its current portal's: a changed portal leaves the old row behind).</summary>
    public static async Task<int> DeleteAsync(AppDbContext db, string webStoreId)
    {
        var deleted = 0;
        foreach (var portal in All)
        {
            await using var cmd = Command(db, $"DELETE FROM dbo.{portal.Table} WHERE WebStoreId = @id", ("@id", webStoreId));
            deleted += await cmd.ExecuteNonQueryAsync();
        }
        return deleted;
    }

    /// <summary>Creates the web store's row if it has none (other columns take their database defaults), then writes the changes.</summary>
    public static async Task SaveAsync(AppDbContext db, Portal portal, string webStoreId, List<(ConfigField Field, object Value)> changes)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await using (var insert = Command(db, $"INSERT INTO dbo.{portal.Table} (WebStoreId) SELECT @id WHERE NOT EXISTS (SELECT 1 FROM dbo.{portal.Table} WHERE WebStoreId = @id)", ("@id", webStoreId)))
            await insert.ExecuteNonQueryAsync();
        var set = string.Join(", ", changes.Select((c, i) => $"[{c.Field.Column}] = @p{i}"));
        var args = changes.Select((c, i) => ($"@p{i}", c.Value)).Append(("@id", (object)webStoreId)).ToArray();
        await using (var update = Command(db, $"UPDATE dbo.{portal.Table} SET {set} WHERE WebStoreId = @id", args))
            await update.ExecuteNonQueryAsync();
        await tx.CommitAsync();
    }

    private static DbCommand Command(AppDbContext db, string sql, params (string Name, object Value)[] args)
    {
        var cmd = db.Database.GetDbConnection().CreateCommand();
        cmd.CommandText = sql;
        cmd.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        foreach (var (name, value) in args)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = name;
            p.Value = value;
            if (value is System.DateTime) p.DbType = DbType.DateTime2;
            cmd.Parameters.Add(p);
        }
        return cmd;
    }
}
