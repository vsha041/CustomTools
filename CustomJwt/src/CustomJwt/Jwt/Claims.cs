using System.Globalization;
using System.Text.Json;

namespace CustomJwt.Jwt;

public sealed record ClaimRow(string Name, string Value, string Description);

public static class Claims
{
    private static readonly HashSet<string> DateClaims = ["exp", "nbf", "iat", "auth_time", "updated_at"];

    private static readonly Dictionary<string, string> HeaderDescriptions = new()
    {
        ["alg"] = "Algorithm used to sign the token",
        ["typ"] = "Type of token",
        ["cty"] = "Content type of the payload",
        ["kid"] = "Key ID: which key signed the token",
        ["jku"] = "Link to the signer's key set (not used by this app)",
        ["jwk"] = "Public key supplied by the token (not used by this app)",
        ["x5u"] = "Link to the signer's certificate (not used by this app)",
        ["x5c"] = "Certificate chain supplied by the token (not used by this app)",
        ["x5t"] = "SHA-1 thumbprint of the signing certificate",
        ["x5t#S256"] = "SHA-256 thumbprint of the signing certificate",
        ["crit"] = "Extensions that the receiver must understand",
        ["enc"] = "Algorithm used to encrypt the content",
        ["zip"] = "Compression used before encryption",
    };

    private static readonly Dictionary<string, string> PayloadDescriptions = new()
    {
        ["iss"] = "Issuer: who created the token",
        ["sub"] = "Subject: who or what the token is about",
        ["aud"] = "Audience: who the token is meant for",
        ["exp"] = "Expiry: the token must not be accepted from this time",
        ["nbf"] = "Not before: the token must not be accepted before this time",
        ["iat"] = "Issued at: when the token was created",
        ["jti"] = "JWT ID: unique identifier for this token",
        ["auth_time"] = "When the user signed in",
        ["updated_at"] = "When the user's details last changed",
        ["azp"] = "Authorized party: the client the token was issued to",
        ["client_id"] = "Client the token was issued to",
        ["nonce"] = "Value linking the token to one sign-in request",
        ["acr"] = "How strongly the user was authenticated",
        ["amr"] = "Authentication methods used",
        ["at_hash"] = "Hash of the matching access token",
        ["c_hash"] = "Hash of the matching authorization code",
        ["sid"] = "Session ID",
        ["scope"] = "Permissions granted",
        ["scp"] = "Permissions granted (Microsoft Entra ID)",
        ["roles"] = "Roles granted",
        ["groups"] = "Groups the user belongs to",
        ["name"] = "Full name",
        ["given_name"] = "First name",
        ["family_name"] = "Last name",
        ["preferred_username"] = "User name for display",
        ["email"] = "Email address",
        ["email_verified"] = "Whether the email address has been confirmed",
        ["tid"] = "Tenant ID (Microsoft Entra ID)",
        ["oid"] = "Object ID of the user or app (Microsoft Entra ID)",
        ["appid"] = "Client application ID (Microsoft Entra ID)",
        ["upn"] = "User principal name (Microsoft Entra ID)",
        ["ver"] = "Token version",
    };

    public static IReadOnlyList<ClaimRow> DescribeHeader(JsonElement header) =>
        [.. header.EnumerateObject().Select(p => new ClaimRow(p.Name, Format(p.Value), Find(HeaderDescriptions, p.Name)))];

    public static IReadOnlyList<ClaimRow> DescribePayload(JsonElement payload, TimeZoneInfo zone) =>
        [.. payload.EnumerateObject().Select(p => new ClaimRow(
            p.Name,
            DateClaims.Contains(p.Name) ? $"{Format(p.Value)}\n{DescribeDate(p.Value, zone)}" : Format(p.Value),
            Find(PayloadDescriptions, p.Name)))];

    /// <summary>JWT dates are seconds since 1970 in UTC, and may have a fraction.</summary>
    public static bool TryReadDate(JsonElement value, out DateTimeOffset date)
    {
        date = default;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var seconds)
            || !(seconds >= DateTimeOffset.MinValue.ToUnixTimeSeconds() && seconds < DateTimeOffset.MaxValue.ToUnixTimeSeconds()))
        {
            return false;
        }

        date = DateTimeOffset.UnixEpoch.AddSeconds(seconds);
        return true;
    }

    private static string DescribeDate(JsonElement value, TimeZoneInfo zone)
    {
        if (!TryReadDate(value, out var utc))
        {
            return "Not a valid date (expected a number of seconds since 1970)";
        }

        var local = TimeZoneInfo.ConvertTime(utc, zone);
        return string.Create(CultureInfo.InvariantCulture,
            $"{local:ddd d MMM yyyy HH:mm:ss zzz} local\n{utc:ddd d MMM yyyy HH:mm:ss} UTC");
    }

    private static string Format(JsonElement value) =>
        value.ValueKind == JsonValueKind.String ? value.GetString()! : JwtDecoder.FormatJson(value, indented: false);

    private static string Find(Dictionary<string, string> descriptions, string name) =>
        descriptions.GetValueOrDefault(name, "Custom claim");
}
