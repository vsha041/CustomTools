using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CustomJwt.Jwt;

/// <summary>
/// An example token and the key that verifies it. RSA and EC keys are new each time and the private half is discarded,
/// so no private key is stored in the app or its source.
/// </summary>
public sealed record SampleToken(string Token, string Key)
{
    /// <summary>64 characters: long enough for HS512.</summary>
    private const string Secret = "sample-secret-for-testing-only-which-is-at-least-512-bits-long!!";

    public static SampleToken Create(string algorithm, DateTimeOffset now)
    {
        var header = JsonSerializer.Serialize(new { alg = algorithm, typ = "JWT" });
        var payload = JsonSerializer.Serialize(new
        {
            sub = "1234567890",
            name = "John Doe",
            admin = true,
            iat = now.ToUnixTimeSeconds(),
            exp = now.AddHours(1).ToUnixTimeSeconds(),
        });

        var signingInput = $"{Encode(Encoding.UTF8.GetBytes(header))}.{Encode(Encoding.UTF8.GetBytes(payload))}";
        var (signature, key) = Sign(algorithm, Encoding.ASCII.GetBytes(signingInput));
        return new SampleToken($"{signingInput}.{Encode(signature)}", key);
    }

    private static (byte[] Signature, string Key) Sign(string algorithm, byte[] data)
    {
        if (algorithm == "none")
        {
            return ([], "");
        }

        var hash = SignatureVerifier.Hash(algorithm);
        switch (algorithm[..2])
        {
            case "HS":
                return (CryptographicOperations.HmacData(hash, Encoding.UTF8.GetBytes(Secret), data), Secret);

            case "RS" or "PS":
                using (var rsa = RSA.Create(2048))
                {
                    var padding = algorithm.StartsWith('P') ? RSASignaturePadding.Pss : RSASignaturePadding.Pkcs1;
                    return (rsa.SignData(data, hash, padding), rsa.ExportSubjectPublicKeyInfoPem());
                }

            case "ES":
                var curve = algorithm switch
                {
                    "ES256" => ECCurve.NamedCurves.nistP256,
                    "ES384" => ECCurve.NamedCurves.nistP384,
                    _ => ECCurve.NamedCurves.nistP521,
                };
                using (var ec = ECDsa.Create(curve))
                {
                    return (ec.SignData(data, hash, DSASignatureFormat.IeeeP1363FixedFieldConcatenation), ec.ExportSubjectPublicKeyInfoPem());
                }

            default:
                throw new ArgumentOutOfRangeException(nameof(algorithm), algorithm, "Unknown algorithm.");
        }
    }

    private static string Encode(byte[] bytes) => Base64Url.EncodeToString(bytes);
}
