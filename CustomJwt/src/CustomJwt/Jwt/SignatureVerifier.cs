using System.Security.Cryptography;
using System.Text;

namespace CustomJwt.Jwt;

public enum SignatureStatus
{
    /// <summary>Waiting for a key.</summary>
    KeyNeeded,
    Verified,

    /// <summary>The check ran and the signature does not match.</summary>
    Invalid,

    /// <summary>The token says alg "none", so there is nothing to verify.</summary>
    Unsigned,

    /// <summary>The check could not run, for example because the key is the wrong type.</summary>
    CannotVerify,
}

public sealed record SignatureResult(SignatureStatus Status, string Message, IReadOnlyList<string> Notes)
{
    public SignatureResult(SignatureStatus status, string message) : this(status, message, []) { }
}

/// <summary>
/// Checks JWS signatures with the pasted key only. Keys and links inside the token (jwk, jku, x5c, x5u) are never
/// used, because whoever made the token chose them.
/// </summary>
public static class SignatureVerifier
{
    public static readonly IReadOnlyList<string> Algorithms =
    [
        "HS256", "HS384", "HS512", "RS256", "RS384", "RS512", "ES256", "ES384", "ES512", "PS256", "PS384", "PS512",
    ];

    public static bool UsesSharedSecret(string? algorithm) => algorithm is "HS256" or "HS384" or "HS512";

    public static SignatureResult Verify(DecodedJwt token, string keyText, bool secretIsBase64)
    {
        if (token.Header.Root is null || token.Signature is null)
        {
            return new(SignatureStatus.CannotVerify, "The token must be decoded before its signature can be checked.");
        }

        if (token.Algorithm is not { } algorithm)
        {
            return new(SignatureStatus.CannotVerify, "The header has no \"alg\" value.");
        }

        if (algorithm.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            return new(SignatureStatus.Unsigned, "Not signed (alg \"none\"). Anyone could have written this token.");
        }

        if (!Algorithms.Contains(algorithm))
        {
            return new(SignatureStatus.CannotVerify, $"The algorithm \"{algorithm}\" is not supported.");
        }

        // RFC 7515 section 4.1.11: a token with critical extensions we don't understand must not be accepted.
        if (token.Header.Has("crit"))
        {
            return new(SignatureStatus.CannotVerify, "The header has \"crit\" extensions, which are not supported.");
        }

        if (token.Signature.Length == 0)
        {
            return new(SignatureStatus.Invalid, "The signature is missing.");
        }

        if (string.IsNullOrWhiteSpace(keyText))
        {
            return new(SignatureStatus.KeyNeeded, UsesSharedSecret(algorithm)
                ? "Enter the shared secret to check the signature."
                : "Paste the public key to check the signature.");
        }

        try
        {
            return VerifyWithKey(token, algorithm, keyText, secretIsBase64);
        }
        catch (KeyException e)
        {
            return new(SignatureStatus.CannotVerify, e.Message);
        }
        catch (Exception e) when (e is CryptographicException or ArgumentException or PlatformNotSupportedException)
        {
            return new(SignatureStatus.CannotVerify, "Windows could not use this key. It may be damaged or an unusual size.");
        }
    }

    private static SignatureResult VerifyWithKey(DecodedJwt token, string algorithm, string keyText, bool secretIsBase64)
    {
        var notes = new List<string>();
        var isPlainSecret = UsesSharedSecret(algorithm) && !KeyParser.LooksLikeKeyDocument(keyText);
        var keys = isPlainSecret
            ? [ReadSecret(keyText, secretIsBase64)]
            : SelectKeys(KeyParser.Parse(keyText), algorithm, token.Header.GetString("kid"), notes);

        var data = Encoding.ASCII.GetBytes(token.SigningInput);
        var match = keys.FirstOrDefault(key => Matches(key, algorithm, data, token.Signature!));

        if (match is not null || keys.Count == 1)
        {
            AddKeyNotes(match ?? keys[0], algorithm, notes);
        }

        if (match is not null)
        {
            return new(SignatureStatus.Verified, $"Signature verified with {algorithm}.", notes);
        }

        if (algorithm.StartsWith("ES", StringComparison.Ordinal) && token.Signature!.Length != EcSignatureLength(algorithm))
        {
            notes.Add($"An {algorithm} signature must be {EcSignatureLength(algorithm)} bytes, but this is {token.Signature.Length}.");
        }

        if (isPlainSecret && !secretIsBase64 && keyText.Trim() != keyText)
        {
            notes.Add("The secret starts or ends with a space or line break, which counts as part of it.");
        }

        return new(SignatureStatus.Invalid, keys.Count == 1
            ? "Invalid signature: the token was changed, or this is not the right key."
            : $"Invalid signature: none of the {keys.Count} possible keys match.", notes);
    }

    private static SymmetricKey ReadSecret(string text, bool isBase64)
    {
        if (!isBase64)
        {
            return new SymmetricKey(Encoding.UTF8.GetBytes(text));
        }

        // Accept ordinary Base64 too; it only differs in two characters and the padding.
        var base64Url = string.Concat(text.Where(c => !char.IsWhiteSpace(c))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return JwtDecoder.DecodeBase64Url(base64Url) is { Length: > 0 } bytes
            ? new SymmetricKey(bytes)
            : throw new KeyException("The secret is not valid Base64URL or Base64.");
    }

    private static List<VerificationKey> SelectKeys(KeyCollection collection, string algorithm, string? kid, List<string> notes)
    {
        var keys = collection.Keys;
        if (keys.Count == 0)
        {
            throw new KeyException("The JWKS has no keys in it.");
        }

        if (kid is not null && collection.IsSet)
        {
            keys = [.. keys.Where(k => k.KeyId == kid)];
            if (keys.Count == 0)
            {
                throw new KeyException($"No key in the JWKS has the token's key ID (kid) \"{kid}\".");
            }
        }
        else if (kid is not null && keys[0].KeyId is { } keyId && keyId != kid)
        {
            notes.Add($"The token's key ID (kid) is \"{kid}\", but this key's is \"{keyId}\".");
        }

        var usable = keys.Where(k => WhyUnusable(k, algorithm) is null).ToList();
        if (usable.Count == 0)
        {
            throw new KeyException(keys.Count == 1
                ? WhyUnusable(keys[0], algorithm)!
                : $"None of the {keys.Count} keys in the JWKS can be used with {algorithm}.");
        }

        return usable;
    }

    /// <summary>
    /// The key must fit the token's algorithm. In particular a public key is never used as an HMAC secret: attackers
    /// forge tokens that way, by changing RS256 to HS256 and signing with the public key text.
    /// </summary>
    private static string? WhyUnusable(VerificationKey key, string algorithm)
    {
        if (key is UnusableKey unusable)
        {
            return unusable.Reason;
        }

        if (key.Use is not null and not "sig")
        {
            return $"This JWK is for \"{key.Use}\", not for signatures.";
        }

        if (key.Algorithm is not null && key.Algorithm != algorithm)
        {
            return $"This JWK is for {key.Algorithm}, but the token uses {algorithm}.";
        }

        switch (algorithm[..2])
        {
            case "HS" when key is not SymmetricKey:
                return $"The token uses {algorithm}, which needs a shared secret, but this is a public key. "
                    + "Be careful: changing the algorithm like this is a known way to forge tokens.";
            case "RS" or "PS" when key is not RsaKey:
                return $"The token uses {algorithm}, which needs an RSA key, but this is an {Kind(key)}.";
            case "ES" when (key as EcKey)?.Curve != EcCurve(algorithm):
                return $"The token uses {algorithm}, which needs an EC {EcCurve(algorithm)} key, but this is an {Kind(key)}.";
            default:
                return null;
        }
    }

    private static string Kind(VerificationKey key) => key switch
    {
        RsaKey => "RSA key",
        EcKey ec => $"EC {ec.Curve} key",
        _ => "\"oct\" shared secret",
    };

    private static bool Matches(VerificationKey key, string algorithm, byte[] data, byte[] signature)
    {
        var hash = Hash(algorithm);
        switch (key)
        {
            case SymmetricKey secret:
                return CryptographicOperations.FixedTimeEquals(CryptographicOperations.HmacData(hash, secret.Bytes, data), signature);

            case RsaKey rsaKey:
                using (var rsa = RSA.Create(rsaKey.Parameters))
                {
                    var padding = algorithm.StartsWith("PS", StringComparison.Ordinal) ? RSASignaturePadding.Pss : RSASignaturePadding.Pkcs1;
                    return rsa.VerifyData(data, signature, hash, padding);
                }

            case EcKey ecKey when signature.Length == EcSignatureLength(algorithm):
                using (var ec = ECDsa.Create(ecKey.Parameters))
                {
                    return ec.VerifyData(data, signature, hash, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
                }

            default:
                return false;
        }
    }

    private static void AddKeyNotes(VerificationKey key, string algorithm, List<string> notes)
    {
        notes.Insert(0, $"Key used: {key.Description}{(key.KeyId is null ? "" : $", kid \"{key.KeyId}\"")}.");

        var hashBits = int.Parse(algorithm.AsSpan(2));
        if (key is SymmetricKey secret && secret.Bytes.Length * 8 < hashBits)
        {
            notes.Add($"This secret is weak: {algorithm} needs at least {hashBits} bits.");
        }

        if (key is RsaKey { KeySize: < 2048 })
        {
            notes.Add("This RSA key is weak: at least 2048 bits are required.");
        }

        if (key.HadPrivatePart)
        {
            notes.Add("You pasted a private key. Only the public key is needed here.");
        }
    }

    internal static HashAlgorithmName Hash(string algorithm) => new($"SHA{algorithm[2..]}");

    private static string EcCurve(string algorithm) => algorithm switch
    {
        "ES256" => "P-256",
        "ES384" => "P-384",
        _ => "P-521",
    };

    private static int EcSignatureLength(string algorithm) => algorithm switch
    {
        "ES256" => 64,
        "ES384" => 96,
        _ => 132,
    };
}
