using System.Data;
using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OMS.Web.Data;

namespace OMS.Web.Services;

/// <summary>
/// The carrier configuration tables (tblConfigCarrier*; the user's own tables, not in the EF model) as the Setup → Carriers screens edit them.
/// Key = CarrierId + StoreId (no CompanyId): a company sees the rows of its own stores, and the shared <see cref="DefaultStore"/> rows
/// only a Super Admin sees. Table and column names come only from this list; every value is a SQL parameter.
/// </summary>
public static class CarrierConfig
{
    public const string DefaultStore = "DEFAULT";

    public sealed record Carrier(string Slug, string Name, string Table, ConfigField[] Fields);

    private static ConfigField Text(string column, string label, int max = 100) => new(column, label, ConfigKind.Text, max);

    public static readonly Carrier[] All =
    [
        new("aramex", "Aramex", "tblConfigCarrierAramex",
            [Text("HostURL", "Host URL", 1000), Text("TrackingURL", "Tracking URL", 400), Text("UserName", "User name"), Text("Password", "Password"), Text("AccountNumber", "Account number"), Text("AccountPin", "Account PIN")]),
        new("parxl", "Parxl", "tblConfigCarrierParxl",
            [Text("HostURL", "Host URL", 1000), Text("TrackingURL", "Tracking URL", 400), Text("MerchantName", "Merchant name"), Text("SecretKey", "Secret key", 400)]),
        new("singpost", "SingPost", "tblConfigCarrierSingPost",
            [Text("HostURL", "Host URL", 1000), Text("TrackingURL", "Tracking URL", 400), Text("AccountNo", "Account no"), Text("TicketNo", "Ticket no", 400), Text("APIKey", "API key"), Text("Tracking", "Tracking")]),
        new("spx", "SPX", "tblConfigCarrierSPX",
            [Text("HostURL", "Host URL", 1000), Text("TrackingURL", "Tracking URL", 400), Text("UserId", "User ID"), Text("UserSecret", "User secret"), Text("AppId", "App ID"), Text("SecretKey", "Secret key", 400), new("CollectType", "Collect type", ConfigKind.Number)])
    ];

    public static Carrier? For(string? slug) => All.FirstOrDefault(c => c.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase));

    public sealed record Row(string CarrierId, string StoreId, string HostURL, string TrackingURL, DateTime UpdatedOn, string UpdatedBy);

    /// <summary>The rows whose store is one of <paramref name="storeIds"/>.</summary>
    public static async Task<List<Row>> ListAsync(AppDbContext db, Carrier carrier, IReadOnlyCollection<string> storeIds)
    {
        var rows = new List<Row>();
        if (storeIds.Count == 0) return rows;
        var names = storeIds.Select((_, i) => $"@s{i}").ToList();
        await db.Database.OpenConnectionAsync();
        try
        {
            await using var cmd = Command(db, $"SELECT CarrierId, StoreId, HostURL, TrackingURL, UpdatedOn, UpdatedBy FROM dbo.{carrier.Table} WHERE StoreId IN ({string.Join(", ", names)}) ORDER BY StoreId, CarrierId",
                storeIds.Select((s, i) => (names[i], (object)s)).ToArray());
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) rows.Add(new Row(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetDateTime(4), r.GetString(5)));
            return rows;
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }

    /// <summary>One row as the text the screen shows, or null when there is none.</summary>
    public static async Task<Dictionary<string, string>?> ReadAsync(AppDbContext db, Carrier carrier, string carrierId, string storeId)
    {
        var columns = string.Join(", ", carrier.Fields.Select(f => $"[{f.Column}]"));
        await db.Database.OpenConnectionAsync();
        try
        {
            await using var cmd = Command(db, $"SELECT {columns} FROM dbo.{carrier.Table} WHERE CarrierId = @c AND StoreId = @s", ("@c", carrierId), ("@s", storeId));
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return null;
            return carrier.Fields.ToDictionary(f => f.Column, f => Convert.ToString(r[f.Column], CultureInfo.InvariantCulture) ?? "");
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }

    public static async Task<bool> ExistsAsync(AppDbContext db, Carrier carrier, string carrierId, string storeId) =>
        await ReadAsync(db, carrier, carrierId, storeId) != null;

    /// <summary>Checks the posted values and returns what to write.</summary>
    public static (List<(ConfigField Field, object Value)> Changes, List<string> Errors) Parse(Carrier carrier, IReadOnlyDictionary<string, string> posted)
    {
        var changes = new List<(ConfigField, object)>();
        var errors = new List<string>();
        foreach (var f in carrier.Fields)
        {
            var v = (posted.GetValueOrDefault(f.Column) ?? "").Trim();
            if (f.Kind == ConfigKind.Number)
            {
                if (v == "") changes.Add((f, 0));
                else if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)) changes.Add((f, n));
                else errors.Add($"{f.Label} must be a whole number.");
            }
            else if (v.Length > f.MaxLength) errors.Add($"{f.Label} is longer than {f.MaxLength} characters.");
            else if (f.Column is "HostURL" or "TrackingURL" && v != "" && !(Uri.TryCreate(v, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps))
                errors.Add($"{f.Label} must be a full https:// address.");
            else changes.Add((f, v));
        }
        return (changes, errors);
    }

    /// <summary>Inserts the row when it is new, else updates it; sets UpdatedOn and UpdatedBy.</summary>
    public static async Task SaveAsync(AppDbContext db, Carrier carrier, string carrierId, string storeId, List<(ConfigField Field, object Value)> changes, string userId)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await using (var insert = Command(db, $"INSERT INTO dbo.{carrier.Table} (CarrierId, StoreId) SELECT @c, @s WHERE NOT EXISTS (SELECT 1 FROM dbo.{carrier.Table} WHERE CarrierId = @c AND StoreId = @s)", ("@c", carrierId), ("@s", storeId)))
            await insert.ExecuteNonQueryAsync();
        var set = string.Join(", ", changes.Select((c, i) => $"[{c.Field.Column}] = @p{i}").Append("[UpdatedOn] = @on").Append("[UpdatedBy] = @by"));
        var args = changes.Select((c, i) => ($"@p{i}", c.Value)).Concat([("@on", (object)DateTime.UtcNow), ("@by", userId), ("@c", carrierId), ("@s", storeId)]).ToArray();
        await using (var update = Command(db, $"UPDATE dbo.{carrier.Table} SET {set} WHERE CarrierId = @c AND StoreId = @s", args))
            await update.ExecuteNonQueryAsync();
        await tx.CommitAsync();
    }

    public static async Task DeleteAsync(AppDbContext db, Carrier carrier, string carrierId, string storeId)
    {
        await db.Database.OpenConnectionAsync();
        try
        {
            await using var cmd = Command(db, $"DELETE FROM dbo.{carrier.Table} WHERE CarrierId = @c AND StoreId = @s", ("@c", carrierId), ("@s", storeId));
            await cmd.ExecuteNonQueryAsync();
        }
        finally { await db.Database.CloseConnectionAsync(); }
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
            if (value is DateTime) p.DbType = DbType.DateTime2;
            cmd.Parameters.Add(p);
        }
        return cmd;
    }
}
