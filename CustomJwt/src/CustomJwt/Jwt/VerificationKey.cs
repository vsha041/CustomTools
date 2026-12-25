using System.Security.Cryptography;

namespace CustomJwt.Jwt;

/// <summary>A key read from pasted text. Only the public half of a key pair is ever kept.</summary>
public abstract record VerificationKey(string Description)
{
    /// <summary>The JWK "kid", "alg" and "use" values. Other formats don't have them.</summary>
    public string? KeyId { get; init; }
    public string? Algorithm { get; init; }
    public string? Use { get; init; }

    public bool HadPrivatePart { get; init; }
}

public sealed record RsaKey(RSAParameters Parameters, string Source)
    : VerificationKey($"RSA {Bits(Parameters)}-bit {Source}")
{
    public int KeySize => Bits(Parameters);

    private static int Bits(RSAParameters p) =>
        p.Modulus is [var first, ..] modulus ? modulus.Length * 8 - (byte.LeadingZeroCount(first)) : 0;
}

public sealed record EcKey(ECParameters Parameters, string Curve, string Source)
    : VerificationKey($"EC {Curve} {Source}");

public sealed record SymmetricKey(byte[] Bytes)
    : VerificationKey($"shared secret ({Bytes.Length * 8} bits)");

/// <summary>A JWKS entry this app can't use. Kept so the message can say why if the token points to it.</summary>
public sealed record UnusableKey(string Reason) : VerificationKey("unsupported key");

/// <param name="IsSet">True for a JWKS, where the token's "kid" chooses the key.</param>
public sealed record KeyCollection(IReadOnlyList<VerificationKey> Keys, bool IsSet);

/// <summary>The pasted key can't be used. The message is shown to the user.</summary>
public sealed class KeyException(string message) : Exception(message);
