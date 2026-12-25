using System.Buffers.Text;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CustomJwt.Jwt;

/// <summary>The header or payload: either decoded JSON or the reason it could not be decoded.</summary>
public sealed record JwtPart(JsonElement? Root, string Json, string? Error)
{
    public static JwtPart Failed(string error) => new(null, "", error);

    public string? GetString(string name) =>
        Root is { } root && root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    public bool Has(string name) => Root is { } root && root.TryGetProperty(name, out _);
}

/// <summary>
/// A decoded token. <see cref="Error"/> is the first problem found; the parts that could be read are still available.
/// </summary>
public sealed record DecodedJwt(JwtPart Header, JwtPart Payload, string SigningInput, byte[]? Signature, string? Error)
{
    /// <summary>Null when the token is too damaged to check a signature.</summary>
    public string? Algorithm => Signature is null ? null : Header.GetString("alg");
}

public static partial class JwtDecoder
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, throwOnInvalidBytes: true);

    private static readonly JsonWriterOptions Indented = new()
    {
        Indented = true,
        // Only shown as text in this app, never as HTML, so characters such as + and é can stay readable.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Removes what commonly gets copied along with a token: "Authorization: Bearer", quotes and line breaks.</summary>
    public static string Normalize(string input)
    {
        var token = BearerPrefix().Replace(input.Trim().Trim('"', '\''), "");
        return string.Concat(token.Where(c => !char.IsWhiteSpace(c)));
    }

    public static DecodedJwt Decode(string input)
    {
        var parts = Normalize(input).Split('.');
        var header = DecodeJson(parts[0], "header");

        if (parts.Length == 5)
        {
            const string encrypted = "This is an encrypted token (JWE). Only signed tokens (JWS) can be decoded.";
            return new DecodedJwt(header, JwtPart.Failed(encrypted), "", null, encrypted);
        }

        var payload = parts.Length > 1 ? DecodeJson(parts[1], "payload") : JwtPart.Failed("There is no payload.");
        if (parts.Length != 3)
        {
            var count = $"A JWT has 3 parts separated by dots, but this has {parts.Length}.";
            return new DecodedJwt(header, payload, "", null, count);
        }

        var signature = DecodeBase64Url(parts[2]);
        var error = header.Error ?? payload.Error ?? (signature is null ? "The signature is not valid Base64URL." : null);
        return new DecodedJwt(header, payload, $"{parts[0]}.{parts[1]}", signature, error);
    }

    /// <summary>Strict Base64URL as JWTs require: no padding and no other characters. Null when invalid.</summary>
    public static byte[]? DecodeBase64Url(string text)
    {
        if (!text.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            return null;
        }

        try
        {
            return Base64Url.DecodeFromChars(text);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    public static string FormatJson(JsonElement element, bool indented)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, Indented with { Indented = indented }))
        {
            element.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static JwtPart DecodeJson(string part, string name)
    {
        if (part.Length == 0)
        {
            return JwtPart.Failed($"The {name} is empty.");
        }

        if (DecodeBase64Url(part) is not { } bytes)
        {
            return JwtPart.Failed($"The {name} is not valid Base64URL.");
        }

        try
        {
            using var document = JsonDocument.Parse(StrictUtf8.GetString(bytes));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return JwtPart.Failed($"The {name} is not a JSON object.");
            }

            var root = document.RootElement.Clone();
            return new JwtPart(root, FormatJson(root, indented: true), null);
        }
        // InvalidOperationException: a string holds half of a surrogate pair, such as "\ud800".
        catch (Exception e) when (e is JsonException or DecoderFallbackException or InvalidOperationException)
        {
            return JwtPart.Failed($"The {name} is not valid JSON.");
        }
    }

    [GeneratedRegex(@"^\s*(authorization\s*:\s*)?bearer\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BearerPrefix();
}
