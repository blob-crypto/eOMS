namespace OMS.Web.Services.Marketplace;

/// <summary>Refreshing the Lazada, Shopee and TikTok tokens is turned off (user decision, 2026-12-10): OMS never calls their refresh APIs and
/// never writes tokens to their config tables. A token that has expired or is rejected is reported instead. Set <see cref="Enabled"/> to true to
/// turn refreshing back on. (Zalora is not covered: it asks for a new token with the application's own credentials, it does not refresh one.)</summary>
public static class TokenRefresh
{
    public static readonly bool Enabled = false;

    /// <summary>What the user is told. <paramref name="answer"/> is the portal's own error code and message, when it rejected the token.</summary>
    public static string Expired(string portal, string webStoreId, string table, string answer = "") =>
        (answer.Trim() == "" ? $"The {portal} access token of {webStoreId} has expired."
            : $"{portal} rejected the access token of {webStoreId}, which has probably expired ({answer.Trim()}).")
        + $" Token refreshing is turned off: put a new token in {table}.";
}
