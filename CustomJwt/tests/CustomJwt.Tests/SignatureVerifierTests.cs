using System.Buffers.Text;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using CustomJwt.Jwt;

namespace CustomJwt.Tests;

public class SignatureVerifierTests
{
    private static SignatureResult Verify(string token, string key, bool base64 = false) =>
        SignatureVerifier.Verify(JwtDecoder.Decode(token), key, base64);

    private static void AssertStatus(SignatureResult result, SignatureStatus expected, string text = "") =>
        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(expected), result.Message);
            Assert.That(string.Join(" ", [result.Message, .. result.Notes]), Does.Contain(text));
        });

    [Test]
    public void Verifies_published_examples()
    {
        AssertStatus(Verify(TestTokens.JwtIo, TestTokens.JwtIoSecret), SignatureStatus.Verified);
        AssertStatus(Verify(TestTokens.RfcRs256, TestTokens.RfcRsaJwk), SignatureStatus.Verified, "RSA 2048-bit");
        AssertStatus(Verify(TestTokens.RfcEs256, TestTokens.RfcEcJwk), SignatureStatus.Verified, "EC P-256");
    }

    [TestCaseSource(typeof(SignatureVerifier), nameof(SignatureVerifier.Algorithms))]
    public void Verifies_samples_and_rejects_changes(string algorithm)
    {
        var sample = SampleToken.Create(algorithm, DateTimeOffset.UtcNow);
        AssertStatus(Verify(sample.Token, sample.Key), SignatureStatus.Verified, algorithm);

        var parts = sample.Token.Split('.');
        var changedPayload = $"{parts[0]}.{TestTokens.Encode("""{"admin":true}""")}.{parts[2]}";
        AssertStatus(Verify(changedPayload, sample.Key), SignatureStatus.Invalid);

        var signature = Base64Url.DecodeFromChars(parts[2]);
        signature[^1] ^= 1;
        AssertStatus(Verify($"{parts[0]}.{parts[1]}.{Base64Url.EncodeToString(signature)}", sample.Key), SignatureStatus.Invalid);

        var otherKey = algorithm.StartsWith("HS") ? "another secret" : SampleToken.Create(algorithm, DateTimeOffset.UtcNow).Key;
        AssertStatus(Verify(sample.Token, otherKey), SignatureStatus.Invalid);
    }

    [TestCase("none")]
    [TestCase("None")]
    public void Never_verifies_alg_none(string algorithm)
    {
        var token = TestTokens.Unsigned($$"""{"alg":"{{algorithm}}"}""");
        AssertStatus(Verify(token, ""), SignatureStatus.Unsigned);
        AssertStatus(Verify(token + "AAAA", "any key"), SignatureStatus.Unsigned);
    }

    [Test]
    public void Refuses_a_public_key_as_an_hmac_secret()
    {
        using var rsa = RSA.Create(2048);
        foreach (var publicKey in new[] { rsa.ExportSubjectPublicKeyInfoPem(), TestTokens.Jwk(rsa), rsa.ToXmlString(false) })
        {
            var forged = TestTokens.SignHs256(Encoding.UTF8.GetBytes(publicKey), """{"alg":"HS256"}""");
            AssertStatus(Verify(forged, publicKey), SignatureStatus.CannotVerify, "forge");
        }
    }

    [Test]
    public void Cannot_verify_unusual_headers()
    {
        AssertStatus(Verify(TestTokens.Unsigned("{}"), "k"), SignatureStatus.CannotVerify, "no \"alg\"");
        AssertStatus(Verify(TestTokens.Unsigned("""{"alg":5}"""), "k"), SignatureStatus.CannotVerify, "no \"alg\"");
        AssertStatus(Verify(TestTokens.Unsigned("""{"alg":"EdDSA"}"""), "k"), SignatureStatus.CannotVerify, "not supported");
        AssertStatus(Verify(TestTokens.Unsigned("""{"alg":"hs256"}"""), "k"), SignatureStatus.CannotVerify, "not supported");
        AssertStatus(Verify(TestTokens.SignHs256([1], """{"alg":"HS256","crit":["x"]}"""), "\u0001"), SignatureStatus.CannotVerify, "crit");
        AssertStatus(Verify(TestTokens.Unsigned("""{"alg":"HS256"}"""), "k"), SignatureStatus.Invalid, "missing");
        AssertStatus(Verify("not a token", "k"), SignatureStatus.CannotVerify);
    }

    [Test]
    public void Reads_base64_secrets()
    {
        byte[] secret = [0xfb, 0xff, 0xfe, .. new byte[32]];
        var token = TestTokens.SignHs256(secret, """{"alg":"HS256"}""");

        AssertStatus(Verify(token, Base64Url.EncodeToString(secret), base64: true), SignatureStatus.Verified);
        AssertStatus(Verify(token, Convert.ToBase64String(secret), base64: true), SignatureStatus.Verified);
        AssertStatus(Verify(token, $$"""{"kty":"oct","k":"{{Base64Url.EncodeToString(secret)}}"}"""), SignatureStatus.Verified);
        AssertStatus(Verify(token, Convert.ToBase64String(secret)), SignatureStatus.Invalid);
        AssertStatus(Verify(token, "not base64!", base64: true), SignatureStatus.CannotVerify, "Base64");
    }

    [Test]
    public void Warns_about_the_secret()
    {
        AssertStatus(Verify(TestTokens.JwtIo, TestTokens.JwtIoSecret + "\n"), SignatureStatus.Invalid, "line break");
        AssertStatus(Verify(TestTokens.SignHs256("abc"u8.ToArray(), """{"alg":"HS256"}"""), "abc"), SignatureStatus.Verified, "weak");
        AssertStatus(Verify(TestTokens.JwtIo, " "), SignatureStatus.KeyNeeded);
    }

    [Test]
    public void Reads_every_rsa_key_format()
    {
        using var rsa = RSA.Create(2048);
        var token = TestTokens.SignRs256(rsa, """{"alg":"RS256"}""");
        var request = new CertificateRequest("CN=jwt-test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        // Expired on purpose: certificates only supply the key.
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddYears(-2), DateTimeOffset.UtcNow.AddYears(-1));

        Assert.Multiple(() =>
        {
            AssertStatus(Verify(token, rsa.ExportSubjectPublicKeyInfoPem()), SignatureStatus.Verified);
            AssertStatus(Verify(token, rsa.ExportSubjectPublicKeyInfoPem().Replace("\n", "\\n")), SignatureStatus.Verified);
            AssertStatus(Verify(token, rsa.ExportRSAPublicKeyPem()), SignatureStatus.Verified);
            AssertStatus(Verify(token, certificate.ExportCertificatePem()), SignatureStatus.Verified, "CN=jwt-test");
            AssertStatus(Verify(token, TestTokens.Jwk(rsa)), SignatureStatus.Verified);
            AssertStatus(Verify(token, $"\r\n{rsa.ToXmlString(false)}\r\n"), SignatureStatus.Verified, "XML");
            AssertStatus(Verify(token, rsa.ToXmlString(true)), SignatureStatus.Verified, "private key");
            AssertStatus(Verify(token, rsa.ExportPkcs8PrivateKeyPem()), SignatureStatus.Verified, "private key");
            AssertStatus(Verify(token, rsa.ExportRSAPrivateKeyPem()), SignatureStatus.Verified, "private key");
        });
    }

    [Test]
    public void Reads_rsa_xml_written_by_hand()
    {
        var modulus = Convert.ToBase64String(Base64Url.DecodeFromChars(TestTokens.RfcRsaModulus));
        var xml = $"""
            <?xml version="1.0"?>
            <RSAKeyValue>
              <Modulus>{modulus.Insert(100, "\n    ")}</Modulus>
              <Exponent>AQAB</Exponent>
            </RSAKeyValue>
            """;
        AssertStatus(Verify(TestTokens.RfcRs256, xml), SignatureStatus.Verified);
    }

    [Test]
    public void Reads_ec_pem_formats()
    {
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var input = $"{TestTokens.Encode("""{"alg":"ES256"}""")}.{TestTokens.Encode("{}")}";
        var data = Encoding.ASCII.GetBytes(input);
        var token = $"{input}.{Base64Url.EncodeToString(ec.SignData(data, HashAlgorithmName.SHA256))}";
        var parameters = "-----BEGIN EC PARAMETERS-----\nBggqhkjOPQMBBw==\n-----END EC PARAMETERS-----\n";
        using var certificate = new CertificateRequest("CN=ec-test", ec, HashAlgorithmName.SHA256)
            .CreateSelfSigned(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));

        AssertStatus(Verify(token, ec.ExportSubjectPublicKeyInfoPem()), SignatureStatus.Verified, "P-256");
        AssertStatus(Verify(token, certificate.ExportCertificatePem()), SignatureStatus.Verified, "CN=ec-test");
        AssertStatus(Verify(token, parameters + ec.ExportECPrivateKeyPem()), SignatureStatus.Verified, "private key");

        var der = ec.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        AssertStatus(Verify($"{input}.{Base64Url.EncodeToString(der)}", ec.ExportSubjectPublicKeyInfoPem()), SignatureStatus.Invalid, "must be 64 bytes");
    }

    [Test]
    public void Chooses_the_jwks_key_by_kid()
    {
        using var rsa1 = RSA.Create(2048);
        using var rsa2 = RSA.Create(2048);
        var jwks = $$"""
            {"keys":[
              {"kty":"OKP","crv":"Ed25519","kid":"ed","x":"AA"},
              {{TestTokens.Jwk(rsa1, ",\"kid\":\"one\",\"use\":\"sig\",\"alg\":\"RS256\"")}},
              {{TestTokens.Jwk(rsa2, ",\"kid\":\"two\"")}},
              {{TestTokens.Jwk(rsa2, ",\"kid\":\"enc\",\"use\":\"enc\"")}}
            ]}
            """;

        string Signed(string kid) => TestTokens.SignRs256(rsa2, $$"""{"alg":"RS256","kid":"{{kid}}"}""");

        AssertStatus(Verify(Signed("two"), jwks), SignatureStatus.Verified, "kid \"two\"");
        AssertStatus(Verify(Signed("one"), jwks), SignatureStatus.Invalid);
        AssertStatus(Verify(Signed("three"), jwks), SignatureStatus.CannotVerify, "\"three\"");
        AssertStatus(Verify(Signed("ed"), jwks), SignatureStatus.CannotVerify, "OKP");
        AssertStatus(Verify(Signed("enc"), jwks), SignatureStatus.CannotVerify, "not for signatures");
        AssertStatus(Verify(TestTokens.SignRs256(rsa2, """{"alg":"RS256"}"""), jwks), SignatureStatus.Verified, "kid \"two\"");
    }

    [TestCase("hello", "not a recognised key")]
    [TestCase("{", "could not be read")]
    [TestCase("{}", "not a JWK")]
    [TestCase("""{"keys":[]}""", "no keys")]
    [TestCase("""{"keys":5}""", "must be a list")]
    [TestCase("""{"keys":[5]}""", "not a JSON object")]
    [TestCase("""{"kty":"RSA","e":"AQAB"}""", "\"n\"")]
    [TestCase("""{"kty":"RSA","n":"AA","e":"AQAB"}""", "empty modulus")]
    [TestCase(TestTokens.RfcEcJwk, "needs an RSA key")]
    [TestCase("""{"kty":"oct","k":"AAAA"}""", "needs an RSA key")]
    [TestCase("<RSAKeyValue>", "could not be read")]
    [TestCase("<RSAKeyValue><Modulus>AQAB</Modulus></RSAKeyValue>", "<Exponent>")]
    [TestCase("<RSAKeyValue><Modulus>**</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>", "could not be read")]
    [TestCase("<!DOCTYPE a [<!ENTITY x SYSTEM 'file:///c:/x'>]><RSAKeyValue><Modulus>&x;</Modulus></RSAKeyValue>", "could not be read")]
    [TestCase("-----BEGIN PUBLIC KEY-----\nAAAA\n-----END PUBLIC KEY-----", "could not be read")]
    [TestCase("-----BEGIN PUBLIC KEY-----\nAAAA", "incomplete")]
    [TestCase("-----BEGIN CERTIFICATE-----\nAAAA\n-----END CERTIFICATE-----", "could not be read")]
    [TestCase("-----BEGIN ENCRYPTED PRIVATE KEY-----\nAAAA\n-----END ENCRYPTED PRIVATE KEY-----", "encrypted private key")]
    public void Explains_unusable_keys(string key, string expected) =>
        AssertStatus(Verify(TestTokens.RfcRs256, key), SignatureStatus.CannotVerify, expected);

    [Test]
    public void Explains_the_wrong_curve_and_unsupported_curves()
    {
        var es384 = SampleToken.Create("ES384", DateTimeOffset.UtcNow);
        AssertStatus(Verify(TestTokens.RfcEs256, es384.Key), SignatureStatus.CannotVerify, "needs an EC P-256 key, but this is an EC P-384 key");

        using var other = ECDsa.Create(ECCurve.CreateFromFriendlyName("secp256k1"));
        AssertStatus(Verify(TestTokens.RfcEs256, other.ExportSubjectPublicKeyInfoPem()), SignatureStatus.CannotVerify, "not supported");
    }

    [Test]
    public void App_does_not_reference_networking_or_third_party_assemblies()
    {
        var references = typeof(JwtDecoder).Assembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        Assert.That(references, Has.None.StartsWith("System.Net"));
        Assert.That(references, Has.All.Matches<string>(n =>
            n.StartsWith("System") || n is "PresentationCore" or "PresentationFramework" or "WindowsBase" or "Microsoft.Win32.Registry"));
    }
}
