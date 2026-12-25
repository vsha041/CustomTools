using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace CustomJwt.Jwt;

/// <summary>
/// Reads keys from pasted text: PEM, X.509 certificate, JWK, JWKS or RSAKeyValue XML.
/// Nothing is fetched. Certificates only supply their key; trust and expiry are not checked.
/// </summary>
public static class KeyParser
{
    public const string AcceptedFormats = "a PEM public key, PEM certificate, JWK, JWKS or <RSAKeyValue> XML";

    /// <summary>True when the text is a key document rather than a plain shared secret.</summary>
    public static bool LooksLikeKeyDocument(string text) => IsPem(text) || IsXml(text) || IsJwk(text);

    /// <exception cref="KeyException">The text is not a usable key.</exception>
    public static KeyCollection Parse(string text)
    {
        try
        {
            if (IsPem(text))
            {
                return new KeyCollection([ParsePem(text)], IsSet: false);
            }

            if (IsXml(text))
            {
                return new KeyCollection([ParseXml(text)], IsSet: false);
            }

            if (text.TrimStart().StartsWith('{'))
            {
                return ParseJson(text);
            }
        }
        catch (Exception e) when (e is CryptographicException or FormatException or JsonException or XmlException
                                      or ArgumentException or InvalidOperationException)
        {
            throw new KeyException("The key could not be read. It may be incomplete or damaged.");
        }

        throw new KeyException($"This is not a recognised key. Paste {AcceptedFormats}.");
    }

    private static bool IsPem(string text) => text.Contains("-----BEGIN ", StringComparison.Ordinal);

    private static bool IsXml(string text) =>
        text.TrimStart().StartsWith('<') && text.Contains("RSAKeyValue", StringComparison.Ordinal);

    private static bool IsJwk(string text)
    {
        if (!text.TrimStart().StartsWith('{'))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.TryGetProperty("kty", out _) || document.RootElement.TryGetProperty("keys", out _);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static VerificationKey ParsePem(string text)
    {
        // Keys copied out of JSON or environment variables have "\n" written as two characters.
        ReadOnlySpan<char> rest = text.Replace("\\r", "").Replace("\\n", "\n");

        while (PemEncoding.TryFind(rest, out var fields))
        {
            var label = rest[fields.Label].ToString();
            var der = Convert.FromBase64String(rest[fields.Base64Data].ToString());
            switch (label)
            {
                case "CERTIFICATE":
                    return FromCertificate(der);
                case "PUBLIC KEY":
                    return FromKeyPair(rsa => rsa.ImportSubjectPublicKeyInfo(der, out _),
                        ec => ec.ImportSubjectPublicKeyInfo(der, out _), isPrivate: false);
                case "RSA PUBLIC KEY":
                    return FromKeyPair(rsa => rsa.ImportRSAPublicKey(der, out _), null, isPrivate: false);
                case "PRIVATE KEY":
                    return FromKeyPair(rsa => rsa.ImportPkcs8PrivateKey(der, out _),
                        ec => ec.ImportPkcs8PrivateKey(der, out _), isPrivate: true);
                case "RSA PRIVATE KEY":
                    return FromKeyPair(rsa => rsa.ImportRSAPrivateKey(der, out _), null, isPrivate: true);
                case "EC PRIVATE KEY":
                    return FromKeyPair(null, ec => ec.ImportECPrivateKey(der, out _), isPrivate: true);
                case "ENCRYPTED PRIVATE KEY":
                    throw new KeyException("This is an encrypted private key. Paste the public key instead.");
            }

            // Skip blocks such as "EC PARAMETERS" that OpenSSL writes before the key itself.
            rest = rest[fields.Location.End..];
        }

        throw new KeyException("No usable key was found in the PEM text. It may be incomplete or damaged.");
    }

    private static VerificationKey FromKeyPair(Action<RSA>? importRsa, Action<ECDsa>? importEc, bool isPrivate)
    {
        var source = isPrivate ? "private key" : "public key";

        if (importRsa is not null)
        {
            try
            {
                using var rsa = RSA.Create();
                importRsa(rsa);
                return new RsaKey(rsa.ExportParameters(false), source) { HadPrivatePart = isPrivate };
            }
            catch (CryptographicException) when (importEc is not null)
            {
                // Not RSA; the same PEM label is also used for EC keys.
            }
        }

        using var ec = ECDsa.Create();
        importEc!(ec);
        return FromEc(ec, source) with { HadPrivatePart = isPrivate };
    }

    private static VerificationKey FromCertificate(byte[] der)
    {
        using var certificate = X509CertificateLoader.LoadCertificate(der);
        var source = $"key from certificate {certificate.Subject}";

        using var rsa = certificate.GetRSAPublicKey();
        if (rsa is not null)
        {
            return new RsaKey(rsa.ExportParameters(false), source);
        }

        using var ec = certificate.GetECDsaPublicKey();
        return ec is not null
            ? FromEc(ec, source)
            : throw new KeyException("The certificate doesn't contain an RSA or EC key.");
    }

    private static EcKey FromEc(ECDsa ec, string source)
    {
        var parameters = ec.ExportParameters(false);
        var oid = parameters.Curve.IsNamed ? parameters.Curve.Oid : null;
        var curve = oid?.Value switch
        {
            "1.2.840.10045.3.1.7" => "P-256",
            "1.3.132.0.34" => "P-384",
            "1.3.132.0.35" => "P-521",
            _ => throw new KeyException(
                $"The EC curve {oid?.FriendlyName ?? oid?.Value ?? "in this key"} is not supported. Use P-256, P-384 or P-521."),
        };
        return new EcKey(parameters, curve, source);
    }

    /// <summary>The format written by .NET's RSA.ToXmlString.</summary>
    private static RsaKey ParseXml(string text)
    {
        // No DTDs and no resolver: pasted XML must not be able to open files or URLs.
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        using var reader = XmlReader.Create(new StringReader(text.Trim()), settings);
        var key = XDocument.Load(reader).Descendants().FirstOrDefault(e => e.Name.LocalName == "RSAKeyValue")
            ?? throw new KeyException("The XML has no <RSAKeyValue> element.");

        string? Value(string name) => key.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value;

        if (Value("Modulus") is not { } modulus || Value("Exponent") is not { } exponent)
        {
            throw new KeyException("The <RSAKeyValue> needs both <Modulus> and <Exponent>.");
        }

        return CreateRsa(Convert.FromBase64String(modulus), Convert.FromBase64String(exponent), "public key (XML)")
            with { HadPrivatePart = Value("D") is not null };
    }

    private static KeyCollection ParseJson(string text)
    {
        using var document = JsonDocument.Parse(text);
        var root = document.RootElement;

        if (!root.TryGetProperty("keys", out var keys))
        {
            return root.TryGetProperty("kty", out _)
                ? new KeyCollection([ParseJwk(root)], IsSet: false)
                : throw new KeyException("The JSON is not a JWK (no \"kty\") or a JWKS (no \"keys\").");
        }

        if (keys.ValueKind != JsonValueKind.Array)
        {
            throw new KeyException("The JWKS \"keys\" value must be a list.");
        }

        return new KeyCollection([.. keys.EnumerateArray().Select(ParseJwkInSet)], IsSet: true);
    }

    /// <summary>One bad key in a set must not stop the others from being used.</summary>
    private static VerificationKey ParseJwkInSet(JsonElement jwk)
    {
        try
        {
            return ParseJwk(jwk);
        }
        catch (Exception e) when (e is KeyException or InvalidOperationException)
        {
            var kid = jwk.ValueKind == JsonValueKind.Object ? Text(jwk, "kid") : null;
            return new UnusableKey(e is KeyException ? e.Message : "The JWK is not a JSON object.") { KeyId = kid };
        }
    }

    private static VerificationKey ParseJwk(JsonElement jwk)
    {
        VerificationKey key = Text(jwk, "kty") switch
        {
            "RSA" => CreateRsa(Bytes(jwk, "n"), Bytes(jwk, "e"), "public key (JWK)"),
            "EC" => CreateEc(jwk),
            "oct" => new SymmetricKey(Bytes(jwk, "k")),
            var other => throw new KeyException($"JWK key type \"{other}\" is not supported. Use RSA, EC or oct."),
        };

        return key with
        {
            KeyId = Text(jwk, "kid"),
            Algorithm = Text(jwk, "alg"),
            Use = Text(jwk, "use"),
            HadPrivatePart = key is not SymmetricKey && jwk.TryGetProperty("d", out _),
        };
    }

    private static RsaKey CreateRsa(byte[] modulus, byte[] exponent, string source)
    {
        // Some tools write a leading zero byte, which Windows would count as part of the key size.
        modulus = modulus.AsSpan().TrimStart((byte)0).ToArray();
        exponent = exponent.AsSpan().TrimStart((byte)0).ToArray();
        if (modulus.Length == 0 || exponent.Length == 0)
        {
            throw new KeyException("The RSA key has an empty modulus or exponent.");
        }

        return new RsaKey(new RSAParameters { Modulus = modulus, Exponent = exponent }, source);
    }

    private static EcKey CreateEc(JsonElement jwk)
    {
        var name = Text(jwk, "crv");
        var (curve, size) = name switch
        {
            "P-256" => (ECCurve.NamedCurves.nistP256, 32),
            "P-384" => (ECCurve.NamedCurves.nistP384, 48),
            "P-521" => (ECCurve.NamedCurves.nistP521, 66),
            _ => throw new KeyException($"The EC curve \"{name}\" is not supported. Use P-256, P-384 or P-521."),
        };

        byte[] x = Bytes(jwk, "x"), y = Bytes(jwk, "y");
        if (x.Length != size || y.Length != size)
        {
            throw new KeyException($"The JWK \"x\" and \"y\" values must each be {size} bytes for {name}.");
        }

        return new EcKey(new ECParameters { Curve = curve, Q = new ECPoint { X = x, Y = y } }, name!, "public key (JWK)");
    }

    private static string? Text(JsonElement jwk, string name) =>
        jwk.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static byte[] Bytes(JsonElement jwk, string name) =>
        Text(jwk, name) is { } text && JwtDecoder.DecodeBase64Url(text) is { } bytes
            ? bytes
            : throw new KeyException($"The JWK \"{name}\" value is missing or is not valid Base64URL.");
}
