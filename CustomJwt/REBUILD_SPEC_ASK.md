# CustomJwt · Standalone build specification for GitHub Copilot Ask mode

**For the user.** In VS Code, open Copilot Chat in Ask mode, attach this file and paste the contents of `REBUILD_PROMPT_ASK.md` into the chat. Save each reply's file yourself, then type `Next` for the following one. No original code or earlier conversation is needed.

## 1. Ask mode workflow

**Copilot writes text in chat only.** Stay in Ask mode. Never use tools, change files, run a terminal, build, run tests or ask to switch modes. The commands in section 11 are for the user alone. `Next` only asks for another chat reply.

### Conversation protocol

1. **First reply.** Show the section 2 tree and the checklist below. Name file 01. Give no file contents yet. Stop and wait for `Next`.
2. **One file per Next.** Give its number and exact relative path, then one fenced block with the complete file. Use a longer outer fence for Markdown that contains fences. Include all usings, declarations, methods and closing lines. No stubs, no ellipses standing for missing code, no diffs, no extra files.
3. **Progress.** After each file show one line, for example `Generated 01–04 of 23 | Next 05 src/CustomJwt/Jwt/KeyParser.cs`. Ask the user to check and save the file, then type `Next`. Stop. Never treat `Next` as proof that a file was saved or that it compiles.
4. **Checkpoints.** After files 09, 16 and 22, show the matching command from section 11 and suggest running it before `Next`.
5. **Corrections.** If the user pastes an error or asks a question, pause the sequence. Fix the cause and return one complete replacement file. Name any other file that must change. Keep the original next position. Never weaken or delete a test.
6. **Cut-off replies.** If a reply stops early, the file is still pending. On `Continue`, resume from the last complete line the user gives, without repeating it.
7. **Lost context.** Re-read the relevant sections before each file. If they or an earlier file's names are no longer visible, ask for them instead of guessing. To resume in a new chat, the user attaches this file again, pastes the prompt and says which file is next.
8. **After file 23.** Wait for one more `Next`, then give the review in section 13.

### File order

| Stage | Sections | Files in reply order |
| --- | --- | --- |
| A · Project | 2 | 01 `src/CustomJwt/CustomJwt.csproj` · 02 `src/CustomJwt/app.manifest` |
| B · Logic | 3–7 | 03 `src/CustomJwt/Jwt/VerificationKey.cs` · 04 `src/CustomJwt/Jwt/JwtDecoder.cs` · 05 `src/CustomJwt/Jwt/KeyParser.cs` · 06 `src/CustomJwt/Jwt/SignatureVerifier.cs` · 07 `src/CustomJwt/Jwt/Claims.cs` · 08 `src/CustomJwt/Jwt/TokenLifetime.cs` · 09 `src/CustomJwt/Jwt/SampleToken.cs` |
| | 11 | **Checkpoint 1:** the logic compiles |
| C · Window | 8–9 | 10 `src/CustomJwt/Themes/Light.xaml` · 11 `src/CustomJwt/Themes/Dark.xaml` · 12 `src/CustomJwt/JsonDocumentBuilder.cs` · 13 `src/CustomJwt/App.xaml` · 14 `src/CustomJwt/App.xaml.cs` · 15 `src/CustomJwt/MainWindow.xaml` · 16 `src/CustomJwt/MainWindow.xaml.cs` |
| | 11 | **Checkpoint 2:** the app builds and runs |
| D · Tests | 10 | 17 `CustomJwt.slnx` · 18 `tests/CustomJwt.Tests/CustomJwt.Tests.csproj` · 19 `tests/CustomJwt.Tests/TestTokens.cs` · 20 `tests/CustomJwt.Tests/JwtDecoderTests.cs` · 21 `tests/CustomJwt.Tests/SignatureVerifierTests.cs` · 22 `tests/CustomJwt.Tests/WindowTests.cs` |
| | 11 | **Checkpoint 3:** all 76 tests pass |
| E · Guide | 12 | 23 `README.md` |
| F · Review | 13 | No file |

### What the app is

One WPF window that decodes a pasted JSON Web Token (JWT) and checks its signature with a pasted key. It works completely offline.

**Never add** networking, telemetry, file writes, registry writes, logging, child processes, P/Invoke, a tray icon, startup entries, an admin request or any NuGet package in the app project. The app runs on a managed PC, so its behaviour must stay easy to review. Do not add features that are not described here.

## 2. Project and environment

### Setup for the user

1. Create an empty, writable folder named `CustomJwt` and open it in VS Code with **File → Open Folder**.
2. For each file, use **New File** in the Explorer panel and type its whole relative path, for example `src/CustomJwt/Jwt/JwtDecoder.cs`. VS Code creates the folders.
3. Use the **Copy** button on the chat's code block, paste into the new file and save with Ctrl+S. Don't copy the path or the ``` lines. Keep the default UTF-8 encoding.
4. Files marked "Use exactly" and shown in full in this document can also be copied straight from here.

Needed: Windows 11, a standard account and the .NET 10 SDK or later (`dotnet --list-sdks`). The app needs no NuGet packages. The tests do.

### Tree

```text
CustomJwt/
  CustomJwt.slnx
  README.md
  src/CustomJwt/
    CustomJwt.csproj
    app.manifest
    App.xaml
    App.xaml.cs
    JsonDocumentBuilder.cs
    MainWindow.xaml
    MainWindow.xaml.cs
    Jwt/
      Claims.cs
      JwtDecoder.cs
      KeyParser.cs
      SampleToken.cs
      SignatureVerifier.cs
      TokenLifetime.cs
      VerificationKey.cs
    Themes/
      Dark.xaml
      Light.xaml
  tests/CustomJwt.Tests/
    CustomJwt.Tests.csproj
    JwtDecoderTests.cs
    SignatureVerifierTests.cs
    TestTokens.cs
    WindowTests.cs
```

### File 01 · CustomJwt.csproj

Use exactly:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <!-- Deliberately has no PackageReference: everything comes from .NET itself, so there are no third-party DLLs to approve. -->
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <UseWPF>true</UseWPF>
    <ApplicationManifest>app.manifest</ApplicationManifest>
    <Version>1.0.0</Version>
    <Product>CustomJwt</Product>
    <AssemblyTitle>CustomJwt</AssemblyTitle>
    <Description>Offline JWT decoder and signature verifier.</Description>
    <!-- Keeps the commit id out of the DLL, so an unrelated commit doesn't change its hash. -->
    <IncludeSourceRevisionInInformationalVersion>false</IncludeSourceRevisionInInformationalVersion>
    <!-- WPF0001: Application.ThemeMode (the built-in light/dark theme) is still marked experimental. -->
    <NoWarn>$(NoWarn);WPF0001</NoWarn>
  </PropertyGroup>

  <ItemGroup>
    <!-- System.Net.Http is a default implicit using; this app never uses the network. -->
    <Using Remove="System.Net.Http" />
  </ItemGroup>

</Project>
```

### File 02 · app.manifest

Use exactly:

```xml
<?xml version="1.0" encoding="utf-8"?>
<assembly manifestVersion="1.0" xmlns="urn:schemas-microsoft-com:asm.v1">
  <assemblyIdentity version="1.0.0.0" name="CustomJwt.app"/>

  <!-- Runs as the normal user; never asks for admin. -->
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v2">
    <security>
      <requestedPrivileges xmlns="urn:schemas-microsoft-com:asm.v3">
        <requestedExecutionLevel level="asInvoker" uiAccess="false" />
      </requestedPrivileges>
    </security>
  </trustInfo>

  <compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1">
    <application>
      <!-- Windows 10 and 11 -->
      <supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}" />
    </application>
  </compatibility>

  <!-- Per-monitor DPI awareness, so text stays sharp on every monitor. -->
  <application xmlns="urn:schemas-microsoft-com:asm.v3">
    <windowsSettings>
      <dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true/PM</dpiAware>
      <dpiAwareness xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">PerMonitorV2, PerMonitor</dpiAwareness>
    </windowsSettings>
  </application>
</assembly>
```

### Rules for every C# file

- Use file-scoped namespaces. Files in `Jwt` use `CustomJwt.Jwt`. The other app files use `CustomJwt`. Tests use `CustomJwt.Tests`.
- WPF projects do **not** import `System.IO` implicitly. Add `using System.IO;` wherever `MemoryStream` or `StringReader` is used.
- Code in `Jwt` must not use any WPF type.
- Types in section 3 are public, because the tests use them.

## 3. Public contracts

### File 03 · VerificationKey.cs

Use exactly:

```csharp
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
        p.Modulus is [var first, ..] modulus ? modulus.Length * 8 - byte.LeadingZeroCount(first) : 0;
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
```

### Types in the other logic files

| File | Type | Members |
| --- | --- | --- |
| `JwtDecoder.cs` | `sealed record JwtPart(JsonElement? Root, string Json, string? Error)` | `static JwtPart Failed(string error)` returns null Root and empty Json. `string? GetString(string name)` returns the value only if it is a JSON string. `bool Has(string name)`. |
| | `sealed record DecodedJwt(JwtPart Header, JwtPart Payload, string SigningInput, byte[]? Signature, string? Error)` | `string? Algorithm`: null when Signature is null, otherwise the header's `alg` string. |
| | `static partial class JwtDecoder` | `string Normalize(string input)`, `DecodedJwt Decode(string input)`, `byte[]? DecodeBase64Url(string text)`, `string FormatJson(JsonElement element, bool indented)` |
| `KeyParser.cs` | `static class KeyParser` | `const string AcceptedFormats`, `bool LooksLikeKeyDocument(string text)`, `KeyCollection Parse(string text)` |
| `SignatureVerifier.cs` | `enum SignatureStatus` | `KeyNeeded, Verified, Invalid, Unsigned, CannotVerify` |
| | `sealed record SignatureResult(SignatureStatus Status, string Message, IReadOnlyList<string> Notes)` | Extra constructor `(SignatureStatus status, string message)` with no notes |
| | `static class SignatureVerifier` | `static readonly IReadOnlyList<string> Algorithms`, `bool UsesSharedSecret(string? algorithm)`, `SignatureResult Verify(DecodedJwt token, string keyText, bool secretIsBase64)`, `internal HashAlgorithmName Hash(string algorithm)` |
| `Claims.cs` | `sealed record ClaimRow(string Name, string Value, string Description)` | |
| | `static class Claims` | `IReadOnlyList<ClaimRow> DescribeHeader(JsonElement header)`, `IReadOnlyList<ClaimRow> DescribePayload(JsonElement payload, TimeZoneInfo zone)`, `bool TryReadDate(JsonElement value, out DateTimeOffset date)` |
| `TokenLifetime.cs` | `enum LifetimeStatus` | `Active, NoExpiry, NotYetValid, Expired, InvalidDate` |
| | `sealed record TokenLifetime(LifetimeStatus Status, string Message)` | `static TokenLifetime Evaluate(JsonElement payload, DateTimeOffset now)` |
| `SampleToken.cs` | `sealed record SampleToken(string Token, string Key)` | `static SampleToken Create(string algorithm, DateTimeOffset now)` |

All methods of the static classes are static.

## 4. File 04 · Decoding

**Normalize.** Trim whitespace, then trim surrounding double and single quotes. Remove a prefix matching the regex `^\s*(authorization\s*:\s*)?bearer\s+` (ignore case, culture invariant, use `[GeneratedRegex]`). Then remove every remaining whitespace character, because tokens are often line-wrapped.

**DecodeBase64Url.** JWTs need strict Base64URL. Return null if any character is not an ASCII letter, ASCII digit, `-` or `_`. This also rejects `=` padding. Otherwise return `System.Buffers.Text.Base64Url.DecodeFromChars(text)`, and null on `FormatException`. Empty text gives an empty array.

**FormatJson.** Write the element with `Utf8JsonWriter` to a `MemoryStream`, using `JavaScriptEncoder.UnsafeRelaxedJsonEscaping` and the requested `Indented` value. This keeps numbers as written and characters such as `é` and `+` readable.

**One JSON part** (name is `header` or `payload`). Check in this order. Each failure is `JwtPart.Failed(message)`.

| Condition | Message |
| --- | --- |
| Empty text | `The {name} is empty.` |
| `DecodeBase64Url` returns null | `The {name} is not valid Base64URL.` |
| Invalid UTF-8 or JSON | `The {name} is not valid JSON.` |
| Root is not an object | `The {name} is not a JSON object.` |

Decode the bytes with `new UTF8Encoding(false, throwOnInvalidBytes: true)`, then use `JsonDocument.Parse(string)`. Return `RootElement.Clone()` with its indented JSON. Do the formatting inside the same try block. Catch `JsonException`, `DecoderFallbackException` and `InvalidOperationException`. The last one is thrown when a string holds half of a surrogate pair, such as `"\ud800"`.

**Decode.** Normalize, split on `.` and decode part 0 as the header.

| Parts | Result |
| --- | --- |
| 5 | Encrypted token. Payload failed and Error both use `This is an encrypted token (JWE). Only signed tokens (JWS) can be decoded.` SigningInput empty, Signature null. |
| Not 3 or 5 | Decode part 1 as the payload if present, otherwise fail it with `There is no payload.` Error is `A JWT has 3 parts separated by dots, but this has {count}.` SigningInput empty, Signature null. |
| 3 | SigningInput is part 0, a dot, and part 1 **as text**, never re-encoded. Signature is `DecodeBase64Url(part 2)`. Error is the first of: header error, payload error, `The signature is not valid Base64URL.` if Signature is null. Otherwise null. |

A damaged payload must not hide a readable header.

## 5. File 05 · Reading keys

`AcceptedFormats` is `a PEM public key, PEM certificate, JWK, JWKS or <RSAKeyValue> XML`.

### Recognising the format

| Format | Test |
| --- | --- |
| PEM | Contains `-----BEGIN ` (ordinal) |
| XML | Starts with `<` after trimming the start, and contains `RSAKeyValue` |
| JWK or JWKS | Starts with `{` after trimming the start, parses as JSON, and has a `kty` or `keys` property. False on `JsonException`. |

`LooksLikeKeyDocument` returns true if any row matches.

`Parse` tries PEM, then XML, then any text starting with `{` as JSON. PEM and XML give one key with `IsSet` false. Let `KeyException` pass through. Turn `CryptographicException`, `FormatException`, `JsonException`, `XmlException`, `ArgumentException` and `InvalidOperationException` into `KeyException("The key could not be read. It may be incomplete or damaged.")`. If nothing matches, throw `KeyException($"This is not a recognised key. Paste {AcceptedFormats}.")`.

### PEM

Use these two methods exactly:

```csharp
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
```

**FromCertificate(byte[] der).** Load with `X509CertificateLoader.LoadCertificate`. Source is `key from certificate {certificate.Subject}`. Use `GetRSAPublicKey()`, then `GetECDsaPublicKey()`, exporting public parameters only. If neither exists throw `The certificate doesn't contain an RSA or EC key.` Never build a certificate chain: that can use the network. Expiry and trust are not checked.

**FromEc(ECDsa ec, string source)** returns `EcKey`. Export public parameters and map the curve's `Oid.Value`: `1.2.840.10045.3.1.7` is `P-256`, `1.3.132.0.34` is `P-384`, `1.3.132.0.35` is `P-521`. Otherwise, including curves that are not named, throw `The EC curve {friendly name, or OID, or "in this key"} is not supported. Use P-256, P-384 or P-521.`

### RSA XML

This is the format written by .NET's `RSA.ToXmlString`: `<RSAKeyValue><Modulus>…</Modulus><Exponent>…</Exponent></RSAKeyValue>`. Values are ordinary Base64 and may contain line breaks.

Trim the text and load it with `XmlReader.Create(new StringReader(...), settings)` and `XDocument.Load`. Settings **must** be `DtdProcessing = DtdProcessing.Prohibit` and `XmlResolver = null`, so pasted XML cannot open files or URLs. Do not use `XDocument.Parse` or `RSA.FromXmlString`.

Find the first element, including the root, with local name `RSAKeyValue`. Read its children by local name.

- Not found: `The XML has no <RSAKeyValue> element.`
- Missing modulus or exponent: `The <RSAKeyValue> needs both <Modulus> and <Exponent>.`
- Decode with `Convert.FromBase64String`, then use CreateRsa with source `public key (XML)`. HadPrivatePart is true if a `D` element exists. Never store private values.

**CreateRsa(byte[] modulus, byte[] exponent, string source).** Remove leading zero bytes from both. Throw `The RSA key has an empty modulus or exponent.` if either is then empty. Return an `RsaKey` holding only Modulus and Exponent.

### JWK and JWKS

| JSON | Result |
| --- | --- |
| Has `keys` that is an array | Parse each entry. `IsSet` true. |
| Has `keys` that is not an array | `The JWKS "keys" value must be a list.` |
| Has `kty` | One key, `IsSet` false |
| Neither | `The JSON is not a JWK (no "kty") or a JWKS (no "keys").` |

One bad entry must not stop the rest of a set. In a set, turn a `KeyException` into `UnusableKey(message)` with the entry's `kid`. An entry that is not a JSON object becomes `UnusableKey("The JWK is not a JSON object.")`; reading a property from it throws `InvalidOperationException`.

For each JWK set KeyId, Algorithm and Use from the string values `kid`, `alg` and `use`. HadPrivatePart is true for a non-`oct` key that has `d`.

| `kty` | Reading |
| --- | --- |
| `RSA` | CreateRsa from `n` and `e`, source `public key (JWK)` |
| `EC` | `crv` gives `ECCurve.NamedCurves.nistP256`, `nistP384` or `nistP521` with coordinate sizes 32, 48 and 66 bytes. Other curves: `The EC curve "{name}" is not supported. Use P-256, P-384 or P-521.` If `x` or `y` has another size: `The JWK "x" and "y" values must each be {size} bytes for {name}.` Source `public key (JWK)`. |
| `oct` | `SymmetricKey` from `k` |
| Other | `JWK key type "{kty}" is not supported. Use RSA, EC or oct.` |

Decode byte values with `JwtDecoder.DecodeBase64Url`. If one is missing, not a string or invalid: `The JWK "{name}" value is missing or is not valid Base64URL.`

## 6. File 06 · Checking the signature

`Algorithms`, in this order: HS256, HS384, HS512, RS256, RS384, RS512, ES256, ES384, ES512, PS256, PS384, PS512. `UsesSharedSecret` is true only for the three HS names. Names are case-sensitive. `Hash` returns `new HashAlgorithmName($"SHA{algorithm[2..]}")`.

**Security rules.** These matter more than convenience.

- Only the pasted key is used. Never use `jwk`, `jku`, `x5c` or `x5u` from the token, because whoever made the token chose them.
- `alg` "none" is never verified, whatever the key or signature.
- A public key is never used as an HMAC secret. Attackers forge tokens by changing RS256 to HS256 and signing with the public key text.

### Verify, checked in this order

| Condition | Status | Message |
| --- | --- | --- |
| Header Root or Signature is null | CannotVerify | `The token must be decoded before its signature can be checked.` |
| Algorithm is null | CannotVerify | `The header has no "alg" value.` |
| Algorithm equals `none`, ignoring case | Unsigned | `Not signed (alg "none"). Anyone could have written this token.` |
| Not in Algorithms | CannotVerify | `The algorithm "{algorithm}" is not supported.` |
| Header has `crit` | CannotVerify | `The header has "crit" extensions, which are not supported.` |
| Signature has no bytes | Invalid | `The signature is missing.` |
| Key text is null or whitespace, HS | KeyNeeded | `Enter the shared secret to check the signature.` |
| Key text is null or whitespace, others | KeyNeeded | `Paste the public key to check the signature.` |

Then run the check below. Turn `KeyException` into CannotVerify with its message. Turn `CryptographicException`, `ArgumentException` and `PlatformNotSupportedException` into CannotVerify with `Windows could not use this key. It may be damaged or an unusual size.`

### Finding the key

For an HS algorithm, if `KeyParser.LooksLikeKeyDocument(keyText)` is false the text is a **plain secret**:

- `secretIsBase64` false: the UTF-8 bytes of the text exactly as typed. Do not trim.
- `secretIsBase64` true: remove whitespace, trim trailing `=`, replace `+` with `-` and `/` with `_`, then use `DecodeBase64Url`. If null or empty throw `The secret is not valid Base64URL or Base64.`

In every other case call `KeyParser.Parse` and choose keys, where `kid` is the header's string value:

1. No keys: `The JWKS has no keys in it.`
2. `kid` present and `IsSet`: keep only keys with that KeyId. None left: `No key in the JWKS has the token's key ID (kid) "{kid}".`
3. `kid` present and a single key whose KeyId is present but different: still use it, and add the note `The token's key ID (kid) is "{kid}", but this key's is "{keyId}".`
4. Keep the keys that fit the algorithm. If none fit and there is one key, throw its reason from the table below. If there are several, throw `None of the {count} keys in the JWKS can be used with {algorithm}.`

| Why a key does not fit, checked in order | Reason |
| --- | --- |
| `UnusableKey` | Its Reason |
| Use is present and not `sig` | `This JWK is for "{use}", not for signatures.` |
| Algorithm is present and different | `This JWK is for {key algorithm}, but the token uses {algorithm}.` |
| HS, and not a `SymmetricKey` | `The token uses {algorithm}, which needs a shared secret, but this is a public key. Be careful: changing the algorithm like this is a known way to forge tokens.` |
| RS or PS, and not an `RsaKey` | `The token uses {algorithm}, which needs an RSA key, but this is an {kind}.` |
| ES, and not an `EcKey` on the right curve | `The token uses {algorithm}, which needs an EC {curve} key, but this is an {kind}.` |

Curves: ES256 is P-256, ES384 is P-384, ES512 is P-521. Kind is `RSA key`, `EC {curve} key` or `"oct" shared secret`.

### The cryptographic check

The data is the ASCII bytes of `SigningInput`. Try the remaining keys until one matches. Signature lengths for ES256, ES384 and ES512 are 64, 96 and 132 bytes, returned by `EcSignatureLength`. Use this method exactly:

```csharp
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
```

### Result and notes

| Outcome | Status | Message |
| --- | --- | --- |
| A key matched | Verified | `Signature verified with {algorithm}.` |
| One key, no match | Invalid | `Invalid signature: the token was changed, or this is not the right key.` |
| Several keys, no match | Invalid | `Invalid signature: none of the {count} possible keys match.` |

If a key matched, or there was only one key, describe it in the notes. The first item goes at the start of the list:

- `Key used: {Description}.` or, with a KeyId, `Key used: {Description}, kid "{KeyId}".`
- Secret shorter than the hash size: `This secret is weak: {algorithm} needs at least {bits} bits.`
- RSA key under 2048 bits: `This RSA key is weak: at least 2048 bits are required.`
- HadPrivatePart: `You pasted a private key. Only the public key is needed here.`

Only when the result is Invalid, also add:

- ES with the wrong signature length: `An {algorithm} signature must be {expected} bytes, but this is {actual}.`
- A plain secret, not Base64, that starts or ends with whitespace: `The secret starts or ends with a space or line break, which counts as part of it.`

## 7. Files 07–09 · Claims, expiry and examples

### File 07 · Claims.cs

Return one `ClaimRow` per property, in token order. Value is the string itself for JSON strings, otherwise `FormatJson(value, indented: false)`. Unknown names get the description `Custom claim`. Look header names up in the header table and payload names in the payload table.

| Header | Description |
| --- | --- |
| alg | Algorithm used to sign the token |
| typ | Type of token |
| cty | Content type of the payload |
| kid | Key ID: which key signed the token |
| jku | Link to the signer's key set (not used by this app) |
| jwk | Public key supplied by the token (not used by this app) |
| x5u | Link to the signer's certificate (not used by this app) |
| x5c | Certificate chain supplied by the token (not used by this app) |
| x5t | SHA-1 thumbprint of the signing certificate |
| x5t#S256 | SHA-256 thumbprint of the signing certificate |
| crit | Extensions that the receiver must understand |
| enc | Algorithm used to encrypt the content |
| zip | Compression used before encryption |

| Payload | Description |
| --- | --- |
| iss | Issuer: who created the token |
| sub | Subject: who or what the token is about |
| aud | Audience: who the token is meant for |
| exp | Expiry: the token must not be accepted from this time |
| nbf | Not before: the token must not be accepted before this time |
| iat | Issued at: when the token was created |
| jti | JWT ID: unique identifier for this token |
| auth_time | When the user signed in |
| updated_at | When the user's details last changed |
| azp | Authorized party: the client the token was issued to |
| client_id | Client the token was issued to |
| nonce | Value linking the token to one sign-in request |
| acr | How strongly the user was authenticated |
| amr | Authentication methods used |
| at_hash | Hash of the matching access token |
| c_hash | Hash of the matching authorization code |
| sid | Session ID |
| scope | Permissions granted |
| scp | Permissions granted (Microsoft Entra ID) |
| roles | Roles granted |
| groups | Groups the user belongs to |
| name | Full name |
| given_name | First name |
| family_name | Last name |
| preferred_username | User name for display |
| email | Email address |
| email_verified | Whether the email address has been confirmed |
| tid | Tenant ID (Microsoft Entra ID) |
| oid | Object ID of the user or app (Microsoft Entra ID) |
| appid | Client application ID (Microsoft Entra ID) |
| upn | User principal name (Microsoft Entra ID) |
| ver | Token version |

**Dates.** `exp`, `nbf`, `iat`, `auth_time` and `updated_at` are seconds since 1970 in UTC and may have a fraction. `TryReadDate` accepts only a JSON number whose double value is at least `DateTimeOffset.MinValue.ToUnixTimeSeconds()` and less than `DateTimeOffset.MaxValue.ToUnixTimeSeconds()`. Convert with `DateTimeOffset.UnixEpoch.AddSeconds(seconds)`.

A date claim's Value has the raw value, then extra lines separated by `\n`. Use the invariant culture, format `ddd d MMM yyyy HH:mm:ss`, with ` zzz` added to the local line:

```text
1516239022
Thu 18 Jan 2018 14:30:22 +13:00 local
Thu 18 Jan 2018 01:30:22 UTC
```

An unreadable date has the raw value, then `Not a valid date (expected a number of seconds since 1970)`.

### File 08 · TokenLifetime.cs

There is no grace period. Check in this order:

| Condition | Status | Message |
| --- | --- | --- |
| `exp` present but not a valid date | InvalidDate | `The expiry (exp) is not a valid date in seconds.` |
| `nbf` present but not a valid date | InvalidDate | `The "not before" date (nbf) is not a valid date in seconds.` |
| now is at or after `exp` | Expired | `Expired {time} ago.` |
| now is before `nbf` | NotYetValid | `Not valid yet: starts in {time}.` |
| no `exp` | NoExpiry | `No expiry date (exp) in the token.` |
| otherwise | Active | `Not expired: {time} left.` |

Describe a time with its two largest units, for example `2 days 3 hours`, `1 hour 5 minutes`, `59 minutes 58 seconds` or `1 second`. Use the singular for 1. Show days alone when there are 7 or more, or when the hours are zero.

### File 09 · SampleToken.cs

Used by the **Generate example** menu. The header is `{"alg":"{algorithm}","typ":"JWT"}`. The payload has, in order, `sub` "1234567890", `name` "John Doe", `admin` true, `iat` now, and `exp` one hour later, both as whole Unix seconds. Serialize with `JsonSerializer` and encode with `Base64Url.EncodeToString`. Sign the ASCII bytes of `header.payload`.

| Algorithm | Signing | Key returned |
| --- | --- | --- |
| none | Empty signature. The token still ends with a dot. | Empty |
| HS | `CryptographicOperations.HmacData` with the secret `sample-secret-for-testing-only-which-is-at-least-512-bits-long!!` | That secret |
| RS, PS | A new `RSA.Create(2048)`, Pkcs1 or Pss padding | `ExportSubjectPublicKeyInfoPem()` |
| ES | A new `ECDsa` key on the algorithm's curve, IeeeP1363 format | `ExportSubjectPublicKeyInfoPem()` |

Dispose each key pair after use. Never put a private key in the source or the result.

## 8. Files 10–15 · Appearance

### Files 10 and 11 · Themes

Each is a `ResourceDictionary` of `SolidColorBrush` resources with these keys:

| Key | Light.xaml | Dark.xaml |
| --- | --- | --- |
| TokenHeaderBrush | #C2410C | #FDBA74 |
| TokenPayloadBrush | #7C3AED | #C4B5FD |
| TokenSignatureBrush | #15803D | #86EFAC |
| JsonNameBrush | #1E3A5F | #93C5FD |
| JsonStringBrush | #15803D | #86EFAC |
| JsonNumberBrush | #1D4ED8 | #7DD3FC |
| JsonLiteralBrush | #C2410C | #FDBA74 |
| StatusGoodBrush | #15803D | #86EFAC |
| StatusBadBrush | #B91C1C | #FCA5A5 |
| StatusWarningBrush | #92400E | #FCD34D |

### File 12 · JsonDocumentBuilder.cs

Use exactly:

```csharp
using System.Text.RegularExpressions;
using System.Windows.Documents;

namespace CustomJwt;

/// <summary>Turns formatted JSON into coloured text. Colours are resource references, so they follow the theme.</summary>
internal static partial class JsonDocumentBuilder
{
    public static IEnumerable<Paragraph> Build(string json)
    {
        foreach (var line in json.ReplaceLineEndings("\n").Split('\n'))
        {
            var paragraph = new Paragraph();
            var position = 0;
            foreach (Match match in JsonToken().Matches(line))
            {
                paragraph.Inlines.Add(new Run(line[position..match.Index]));
                paragraph.Inlines.Add(Colored(match.Value, match switch
                {
                    _ when match.Groups["name"].Success => "JsonNameBrush",
                    _ when match.Groups["string"].Success => "JsonStringBrush",
                    _ when match.Groups["literal"].Success => "JsonLiteralBrush",
                    _ => "JsonNumberBrush",
                }));
                position = match.Index + match.Length;
            }

            paragraph.Inlines.Add(new Run(line[position..]));
            yield return paragraph;
        }
    }

    public static Run Colored(string text, string brushKey)
    {
        var run = new Run(text);
        run.SetResourceReference(TextElement.ForegroundProperty, brushKey);
        return run;
    }

    [GeneratedRegex("""(?<name>"(?:\\.|[^"\\])*"(?=:))|(?<string>"(?:\\.|[^"\\])*")|(?<literal>\b(?:true|false|null)\b)|-?\d[\d.eE+-]*""")]
    private static partial Regex JsonToken();
}
```

### File 13 · App.xaml

Use exactly. There is no `StartupUri`, because the theme must be set before the window opens:

```xml
<Application x:Class="CustomJwt.App"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             Startup="OnStartup" />
```

### File 14 · App.xaml.cs

Use exactly:

```csharp
using System.Windows;
using Microsoft.Win32;

namespace CustomJwt;

public partial class App : Application
{
    private ResourceDictionary? _palette;

    public bool IsDark { get; private set; }

    /// <summary>Switches WPF's built-in light/dark theme together with this app's own text colours.</summary>
    public void SetTheme(bool dark)
    {
        IsDark = dark;
        ThemeMode = dark ? ThemeMode.Dark : ThemeMode.Light;

        var palette = new ResourceDictionary
        {
            Source = new Uri($"/CustomJwt;component/Themes/{(dark ? "Dark" : "Light")}.xaml", UriKind.Relative),
        };
        Resources.MergedDictionaries.Add(palette);
        if (_palette is not null)
        {
            Resources.MergedDictionaries.Remove(_palette);
        }

        _palette = palette;
    }

    private void OnStartup(object sender, StartupEventArgs e)
    {
        SetTheme(WindowsUsesDarkTheme());
        new MainWindow().Show();
    }

    /// <summary>Only reads the setting. The app never writes to the registry.</summary>
    private static bool WindowsUsesDarkTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is 0;
    }
}
```

### File 15 · MainWindow.xaml

Window: class `CustomJwt.MainWindow`, title `JWT Decoder`, 1240 × 860, minimum 860 × 600, centred on screen.

Use these resources exactly. The `BasedOn` styles keep WPF's built-in theme, and the `DynamicResource` names come from that theme:

```xml
    <Window.Resources>
        <FontFamily x:Key="CodeFont">Cascadia Mono, Consolas</FontFamily>

        <Style x:Key="Card" TargetType="Border">
            <Setter Property="Background" Value="{DynamicResource CardBackgroundFillColorDefaultBrush}" />
            <Setter Property="BorderBrush" Value="{DynamicResource CardStrokeColorDefaultBrush}" />
            <Setter Property="BorderThickness" Value="1" />
            <Setter Property="CornerRadius" Value="8" />
            <Setter Property="Padding" Value="12" />
        </Style>

        <Style x:Key="Heading" TargetType="TextBlock">
            <Setter Property="FontSize" Value="15" />
            <Setter Property="FontWeight" Value="SemiBold" />
            <Setter Property="VerticalAlignment" Value="Center" />
        </Style>

        <Style x:Key="Secondary" TargetType="TextBlock">
            <Setter Property="Foreground" Value="{DynamicResource TextFillColorSecondaryBrush}" />
            <Setter Property="TextWrapping" Value="Wrap" />
        </Style>

        <Style x:Key="Status" TargetType="TextBlock">
            <Setter Property="TextWrapping" Value="Wrap" />
            <Setter Property="Margin" Value="0,6,0,0" />
            <Setter Property="AutomationProperties.LiveSetting" Value="Polite" />
        </Style>

        <Style x:Key="SmallButton" TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
            <Setter Property="Padding" Value="10,3" />
            <Setter Property="Margin" Value="6,0,0,0" />
        </Style>

        <Style x:Key="CodeBox" TargetType="RichTextBox" BasedOn="{StaticResource {x:Type RichTextBox}}">
            <Setter Property="FontFamily" Value="{StaticResource CodeFont}" />
            <Setter Property="FontSize" Value="14" />
            <Setter Property="Padding" Value="8" />
            <Setter Property="VerticalScrollBarVisibility" Value="Auto" />
            <Setter Property="IsUndoEnabled" Value="False" />
            <Style.Resources>
                <Style TargetType="Paragraph">
                    <Setter Property="Margin" Value="0" />
                    <Setter Property="LineHeight" Value="21" />
                </Style>
            </Style.Resources>
        </Style>

        <!-- One claim: its name, then its value with an explanation underneath. -->
        <DataTemplate x:Key="ClaimTemplate">
            <Border BorderBrush="{DynamicResource CardStrokeColorDefaultBrush}" BorderThickness="0,0,0,1" Padding="4,7">
                <Grid>
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="130" />
                        <ColumnDefinition Width="*" />
                    </Grid.ColumnDefinitions>
                    <TextBlock Text="{Binding Name}" FontFamily="{StaticResource CodeFont}" Foreground="{DynamicResource JsonNameBrush}"
                               TextWrapping="Wrap" Margin="0,0,10,0" />
                    <StackPanel Grid.Column="1">
                        <TextBlock Text="{Binding Value}" FontFamily="{StaticResource CodeFont}" TextWrapping="Wrap" />
                        <TextBlock Text="{Binding Description}" Style="{StaticResource Secondary}" FontSize="12" Margin="0,2,0,0" />
                    </StackPanel>
                </Grid>
            </Border>
        </DataTemplate>
    </Window.Resources>
```

**Layout.** The root Grid has margin `20,12,20,20`, a title row (Auto) and a content row (`*`). The content row has two equal `*` columns, minimum widths 300 and 380, with a 16-pixel gap. The left column is one Card. The right column has three Cards in rows `2.1*`, `3.4*` and `2.7*`, with 12-pixel gaps.

```text
JWT Decoder                                        [Generate example ▾] [Dark theme]
Works offline. Nothing you paste is saved or sent anywhere.
+- Encoded token ---- [Copy] [Clear] -+  +- [Header | Claims breakdown] ---- [Copy] -+
| TokenBox                            |  | HeaderBox / HeaderClaims                  |
|                                     |  +- [Payload | Claims breakdown] --- [Copy] -+
|                                     |  | PayloadBox / PayloadClaims                |
| FormatStatus                        |  +- KeyHeading  [ ] Secret is Base64 [Copy] [Clear] -+
| SignatureSummary                    |  | KeyBox                                    |
| LifetimeText                        |  | SignatureStatusText, SignatureNotes       |
+-------------------------------------+  +-------------------------------------------+
```

Use these names and handlers:

| Name | Control | Settings |
| --- | --- | --- |
| ExampleButton | Button | Content `Generate example ▾`, Click `OnExampleClick`, tooltip `Replace the token and key with a new example`. Its `Button.ContextMenu` is a ContextMenu named **ExampleMenu**, filled in code. |
| ThemeButton | Button | Click `OnThemeClick`, left margin 8. Content set in code. |
| TokenBox | RichTextBox | Style CodeBox, `AcceptsReturn="False"`, `AllowDrop="False"`, `TextChanged="OnTokenChanged"`, `DataObject.Pasting="OnTokenPasting"` |
| FormatStatus, SignatureSummary, LifetimeText | TextBlock | Style Status, stacked at the bottom of the left Card |
| HeaderTabs, PayloadTabs | TabControl | First tab `Header` or `Payload`, second tab `Claims breakdown` |
| HeaderBox, PayloadBox | RichTextBox | Style CodeBox, `IsReadOnly="True"`, in the first tab |
| HeaderClaims, PayloadClaims | ItemsControl | `ItemTemplate` is ClaimTemplate, inside a vertical ScrollViewer in the second tab |
| KeyHeading | TextBlock | Style Heading. Text set in code. |
| Base64Box | CheckBox | Content `Secret is Base64`, Click `OnKeyChanged`, tooltip `Turn on if the secret is written as Base64URL or Base64` |
| KeyBox | TextBox | `AcceptsReturn="True"`, wrapping, CodeFont, size 13, padding 8, `VerticalContentAlignment="Top"`, automatic vertical scroll bar, `TextChanged="OnKeyChanged"` |
| SignatureStatusText | TextBlock | Style Status |
| SignatureNotes | TextBlock | Style Secondary, size 12, margin `0,4,0,0` |

- The Copy and Clear buttons use style SmallButton and need no names. Their handlers are `OnCopyTokenClick`, `OnClearTokenClick`, `OnCopyHeaderClick`, `OnCopyPayloadClick`, `OnCopyKeyClick` and `OnClearKeyClick`.
- Put each TabControl and its Copy button in the same Grid cell, with the button aligned top right.
- Put SignatureStatusText and SignatureNotes in a StackPanel inside a ScrollViewer with `MaxHeight="92"`, docked at the bottom, so long messages cannot push KeyBox out of view.
- In a DockPanel, list the docked elements first and the filling element last. Right-docked buttons appear in reverse order, so list Clear before Copy.
- Set `AutomationProperties.Name` on the boxes and on the Copy and Clear buttons, for example `Copy token`.

## 9. File 16 · MainWindow.xaml.cs

Usings: `System.Runtime.InteropServices`, `System.Windows`, `System.Windows.Controls`, `System.Windows.Controls.Primitives`, `System.Windows.Documents`, `System.Windows.Threading`, `CustomJwt.Jwt`.

### Token box

The token is coloured by rebuilding the box's text after every edit. Use this code exactly. The comparison with `_coloredText` prevents a crash: WPF also raises TextChanged while it applies a new theme, and the text must not be rebuilt at that moment.

```csharp
    /// <summary>Far larger than any real token. Stops an accidental paste of a big file from freezing the window.</summary>
    private const int MaxTokenLength = 50_000;

    private DecodedJwt? _token;
    private string _coloredText = "";
    private bool _isColoring;

    private string TokenText
    {
        get => new TextRange(TokenBox.Document.ContentStart, TokenBox.Document.ContentEnd).Text.TrimEnd('\r', '\n');
        set
        {
            ColorToken(value, value.Length);
            ShowToken();
        }
    }

    private void OnTokenChanged(object sender, TextChangedEventArgs e)
    {
        // WPF also raises this event when only colours change, such as on a theme switch. The text must not be
        // rebuilt then, because WPF is still walking through it.
        if (_isColoring || !IsInitialized || TokenText == _coloredText)
        {
            return;
        }

        var caret = new TextRange(TokenBox.Document.ContentStart, TokenBox.CaretPosition).Text.Length;
        ColorToken(TokenText, caret);
        ShowToken();
    }

    /// <summary>Pastes only the token itself: no formatting, line breaks or "Bearer" prefix.</summary>
    private void OnTokenPasting(object sender, DataObjectPastingEventArgs e)
    {
        var text = JwtDecoder.Normalize(e.DataObject.GetData(DataFormats.UnicodeText) as string ?? "");
        if (text.Length == 0)
        {
            e.CancelCommand();
        }
        else if (text.Length > MaxTokenLength)
        {
            e.CancelCommand();
            MessageBox.Show(this, $"That text is too long to be a token ({text.Length:N0} characters).", Title);
        }
        else
        {
            e.DataObject = new DataObject(DataFormats.UnicodeText, text);
            e.FormatToApply = DataFormats.UnicodeText;
        }
    }

    /// <summary>Rewrites the token with one colour per part and puts the caret back.</summary>
    private void ColorToken(string text, int caret)
    {
        var paragraph = new Paragraph();
        var parts = text.Split('.', 3);
        string[] brushes = ["TokenHeaderBrush", "TokenPayloadBrush", "TokenSignatureBrush"];
        for (var i = 0; i < parts.Length; i++)
        {
            if (i > 0)
            {
                paragraph.Inlines.Add(new Run("."));
            }

            paragraph.Inlines.Add(JsonDocumentBuilder.Colored(parts[i], brushes[i]));
        }

        _coloredText = text;
        _isColoring = true;
        try
        {
            TokenBox.Document.Blocks.Clear();
            TokenBox.Document.Blocks.Add(paragraph);

            foreach (var run in paragraph.Inlines.OfType<Run>())
            {
                if (caret <= run.Text.Length)
                {
                    TokenBox.CaretPosition = run.ContentStart.GetPositionAtOffset(caret) ?? run.ContentEnd;
                    break;
                }

                caret -= run.Text.Length;
            }
        }
        finally
        {
            _isColoring = false;
        }
    }
```

### Constructor

1. Call `InitializeComponent()`.
2. Fill ExampleMenu with a MenuItem for `none`, then one for each of `SignatureVerifier.Algorithms`. Clicking one shows that example.
3. Set the ThemeButton text and call `ShowToken()`.
4. Start a one-second `DispatcherTimer` that refreshes only the expiry status, so it stays right while the window is open. Stop it on Closed.
5. Focus TokenBox on Loaded.

### Showing results

Write one helper that sets a TextBlock's text, sets its Foreground with `SetResourceReference(TextBlock.ForegroundProperty, key)`, and collapses it when the text is empty. "Neutral" below is `TextFillColorSecondaryBrush`. Good, Bad and Warning are the three Status brushes. Each status starts with its symbol, so meaning never depends on colour alone.

**ShowToken** sets `_token` to null when the box is blank, otherwise to `JwtDecoder.Decode(TokenText)`. It then updates:

- FormatStatus: neutral `Paste a JWT above to decode it.` when blank; bad `✗ {Error}`; or good `✓ Decoded: the token is well formed.`
- HeaderBox and PayloadBox: clear the document, then add either one paragraph with the part's error in the Bad brush, or `JsonDocumentBuilder.Build(part.Json)`. Scroll to the top.
- HeaderClaims and PayloadClaims `ItemsSource`: `Claims.DescribeHeader` and `Claims.DescribePayload` with `TimeZoneInfo.Local`, or null when that part has no Root.
- The expiry status and the signature status.

**Expiry** goes in LifetimeText. It is empty when the payload has no Root. Otherwise show the `TokenLifetime.Evaluate` message for `DateTimeOffset.UtcNow`: Active is good with `✓ `, NoExpiry is neutral with no symbol, NotYetValid is a warning with `⚠ `, Expired and InvalidDate are bad with `✗ `.

**Signature.** KeyHeading is `Shared secret` for HS, `Public key` for the other supported algorithms, and `Secret or public key` otherwise. Base64Box is visible only for HS. With no token, SignatureStatusText is neutral `Used to check the signature. Accepts a shared secret, {KeyParser.AcceptedFormats}.`, and SignatureSummary and SignatureNotes are empty. Otherwise call `SignatureVerifier.Verify(_token, KeyBox.Text, Base64Box.IsChecked == true)`, show the notes one per line, and use:

| Status | Brush | SignatureStatusText | SignatureSummary |
| --- | --- | --- | --- |
| Verified | Good | `✓ {Message}` | `✓ Signature verified.` |
| Invalid | Bad | `✗ {Message}` | `✗ Invalid signature.` |
| Unsigned | Bad | `✗ {Message}` | `✗ Not signed.` |
| KeyNeeded | Neutral | `{Message}` | `Signature not checked: no key entered.` |
| CannotVerify | Warning | `⚠ {Message}` | `⚠ Signature could not be checked.` |

### Handlers

- `OnKeyChanged(object sender, RoutedEventArgs e)` serves both KeyBox and Base64Box. Return if `!IsInitialized`, otherwise refresh the signature status.
- `OnExampleClick` opens ExampleMenu below ExampleButton: set `PlacementTarget`, `Placement = PlacementMode.Bottom`, then `IsOpen = true`.
- Showing an example: create a `SampleToken`, uncheck Base64Box, set `KeyBox.Text`, then set `TokenText`.
- `OnThemeClick`: if `Application.Current is App app`, call `app.SetTheme(!app.IsDark)` and update the button. The button names the theme it switches **to**: `Light theme` when dark, otherwise `Dark theme`.
- Clear handlers empty their box and focus it.
- Copy handlers copy the token, header JSON, payload JSON or key. Do nothing for empty text. Use `Clipboard.SetDataObject(text, copy: true)` and catch `ExternalException`, showing `The clipboard is being used by another app. Try again.`

## 10. Files 17–22 · Tests

There are **76 cases**: 28 in JwtDecoderTests, 43 in SignatureVerifierTests and 5 in WindowTests. Count each `TestCase` as one. Use NUnit's `Assert.That`, and `Assert.Multiple` for several checks.

### File 17 · CustomJwt.slnx

Use exactly:

```xml
<Solution>
  <Project Path="src/CustomJwt/CustomJwt.csproj" />
  <Project Path="tests/CustomJwt.Tests/CustomJwt.Tests.csproj" />
</Solution>
```

### File 18 · CustomJwt.Tests.csproj

Use exactly:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net10.0-windows</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <UseWPF>true</UseWPF>
    <IsPackable>false</IsPackable>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.0" />
    <PackageReference Include="NUnit" Version="4.3.2" />
    <PackageReference Include="NUnit.Analyzers" Version="4.7.0" />
    <PackageReference Include="NUnit3TestAdapter" Version="5.0.0" />
  </ItemGroup>

  <ItemGroup>
    <Using Include="NUnit.Framework" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\..\src\CustomJwt\CustomJwt.csproj" />
  </ItemGroup>

</Project>
```

### File 19 · TestTokens.cs

Use exactly. These are published examples, so verification is tested against tokens this app did not create. One wrong character makes a test fail, so **the user should copy this file from this document**, not from the chat.

```csharp
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace CustomJwt.Tests;

/// <summary>Published examples, so verification is checked against tokens this app did not create.</summary>
internal static class TestTokens
{
    /// <summary>The jwt.io HS256 example.</summary>
    public const string JwtIo = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lIiwiYWRtaW4iOnRydWUsImlhdCI6MTUxNjIzOTAyMn0.KMUFsIDTnFmyG3nMiGM6H9FNFUROf3wh7SmqJp-QV30";
    public const string JwtIoSecret = "a-string-secret-at-least-256-bits-long";

    private const string RfcPayload = "eyJpc3MiOiJqb2UiLA0KICJleHAiOjEzMDA4MTkzODAsDQogImh0dHA6Ly9leGFtcGxlLmNvbS9pc19yb290Ijp0cnVlfQ";

    /// <summary>RFC 7515 appendix A.2.</summary>
    public const string RfcRs256 = "eyJhbGciOiJSUzI1NiJ9." + RfcPayload + ".cC4hiUPoj9Eetdgtv3hF80EGrhuB__dzERat0XF9g2VtQgr9PJbu3XOiZj5RZmh7AAuHIm4Bh-0Qc_lF5YKt_O8W2Fp5jujGbds9uJdbF9CUAr7t1dnZcAcQjbKBYNX4BAynRFdiuB--f_nZLgrnbyTyWzO75vRK5h6xBArLIARNPvkSjtQBMHlb1L07Qe7K0GarZRmB_eSN9383LcOLn6_dO--xi12jzDwusC-eOkHWEsqtFZESc6BfI7noOPqvhJ1phCnvWh6IeYI2w9QOYEUipUTI8np6LbgGY9Fs98rqVt5AXLIhWkWywlVmtVrBp0igcN_IoypGlUPQGe77Rw";
    public const string RfcRsaModulus = "ofgWCuLjybRlzo0tZWJjNiuSfb4p4fAkd_wWJcyQoTbji9k0l8W26mPddxHmfHQp-Vaw-4qPCJrcS2mJPMEzP1Pt0Bm4d4QlL-yRT-SFd2lZS-pCgNMsD1W_YpRPEwOWvG6b32690r2jZ47soMZo9wGzjb_7OMg0LOL-bSf63kpaSHSXndS5z5rexMdbBYUsLA9e-KXBdQOS-UTo7WTBEMa2R2CapHg665xsmtdVMTBQY4uDZlxvb3qCo5ZwKh9kG4LT6_I5IhlJH7aGhyxXFvUK-DWNmoudF8NAco9_h9iaGNj8q2ethFkMLs91kzk2PAcDTW9gb54h4FRWyuXpoQ";
    public const string RfcRsaJwk = $$"""{"kty":"RSA","n":"{{RfcRsaModulus}}","e":"AQAB"}""";

    /// <summary>RFC 7515 appendix A.3.</summary>
    public const string RfcEs256 = "eyJhbGciOiJFUzI1NiJ9." + RfcPayload + ".DtEhU3ljbEg8L38VWAfUAqOyKAM6-Xx-F4GawxaepmXFCgfTjDxw5djxLa8ISlSApmWQxfKTUJqPP3-Kg6NU1Q";
    public const string RfcEcJwk = """{"kty":"EC","crv":"P-256","x":"f83OJ3D2xF1Bg8vub9tLe1gHMzV76e8Tus9uPHvRVEU","y":"x_FEzRu9m36HLN_tue659LNpXW6pCyStikYjKIWI5a0"}""";

    public static string Encode(string text) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(text));

    public static string Unsigned(string header, string payload = "{}") => $"{Encode(header)}.{Encode(payload)}.";

    public static string SignRs256(RSA rsa, string header)
    {
        var input = $"{Encode(header)}.{Encode("{}")}";
        var signature = rsa.SignData(Encoding.ASCII.GetBytes(input), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{input}.{Base64Url.EncodeToString(signature)}";
    }

    public static string SignHs256(byte[] secret, string header)
    {
        var input = $"{Encode(header)}.{Encode("{}")}";
        return $"{input}.{Base64Url.EncodeToString(HMACSHA256.HashData(secret, Encoding.ASCII.GetBytes(input)))}";
    }

    public static string Jwk(RSA rsa, string extra = "")
    {
        var p = rsa.ExportParameters(false);
        return $$"""{"kty":"RSA","n":"{{Base64Url.EncodeToString(p.Modulus)}}","e":"{{Base64Url.EncodeToString(p.Exponent)}}"{{extra}}}""";
    }
}
```

### File 20 · JwtDecoderTests.cs — 28 cases

Define `private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement;`.

| Method | Cases | Check |
| --- | ---: | --- |
| Decodes_header_and_payload | 1 | `JwtIo`: no Error, Algorithm `HS256`, payload `name` is `John Doe`. Header Json with `ReplaceLineEndings("\n")` equals `{`, two-space indented `"alg": "HS256",` and `"typ": "JWT"`, then `}`, each on its own line. |
| Ignores_text_copied_with_the_token | 3 | `string.Format(format, JwtIo)` normalizes to `JwtIo` |
| Ignores_line_wrapping | 1 | `JwtIo` with `"\r\n  "` inserted at index 50 decodes without Error |
| Shows_numbers_and_characters_as_written | 1 | `Unsigned` with header `{"alg":"none"}` and payload `{"n":1.50,"big":12345678901234567890123,"t":"é+<日本"}`. Payload Json contains `1.50`, `12345678901234567890123` and `é+<日本`. |
| Explains_what_is_wrong | 9 | `$"{token.Error} {token.Header.Error}"` contains the expected text |
| Reports_bad_json_and_bad_utf8_without_throwing | 1 | Each contains `not valid JSON`: header of `Unsigned("{", "{}")`; payload of the token `e30.eyJhIjoi_yJ9.`; payloads of `Unsigned("{}", …)` with `{"a":"\ud800"}`, with `{"\ud800":1}` (both raw strings, so the backslash is kept) and with 5,000 `[` characters |
| Still_shows_the_header_when_the_payload_is_damaged | 1 | `eyJhbGciOiJIUzI1NiJ9.!!.` still gives header `alg` `HS256` |
| Describes_dates_in_local_time_and_utc | 1 | `DescribePayload` of `{"iat":1516239022}` in a custom +13:00 time zone gives exactly the three lines shown in section 7, joined by `\n` |
| Describes_other_claims | 1 | `{"aud":["a","b"],"mine":null,"exp":1e300}` in UTC: first Value is `["a","b"]`, second Description is `Custom claim`, third Value contains `Not a valid date` |
| Evaluates_lifetime | 9 | `TokenLifetime.Evaluate(Json(payload), DateTimeOffset.FromUnixTimeSeconds(1000)).Status` |

Use these cases exactly:

```csharp
    // Ignores_text_copied_with_the_token(string format)
    [TestCase("Bearer {0}")]
    [TestCase("Authorization: bearer {0}\r\n")]
    [TestCase("  \"{0}\"  ")]

    // Explains_what_is_wrong(string input, string expected)
    [TestCase("", "header is empty")]
    [TestCase("abc", "3 parts")]
    [TestCase("a.b.c.d", "3 parts")]
    [TestCase("a.b.c.d.e", "encrypted token")]
    [TestCase("e30=.e30.", "header is not valid Base64URL")]
    [TestCase("e30.e3+0.", "payload is not valid Base64URL")]
    [TestCase("e30.W10.", "payload is not a JSON object")]
    [TestCase("e30.e30.a", "signature is not valid Base64URL")]
    [TestCase("e30.e30.é", "signature is not valid Base64URL")]

    // Evaluates_lifetime(string payload, LifetimeStatus expected)
    [TestCase("""{}""", LifetimeStatus.NoExpiry)]
    [TestCase("""{"exp":1001}""", LifetimeStatus.Active)]
    [TestCase("""{"exp":1000}""", LifetimeStatus.Expired)]
    [TestCase("""{"exp":1000.5}""", LifetimeStatus.Active)]
    [TestCase("""{"nbf":1000}""", LifetimeStatus.NoExpiry)]
    [TestCase("""{"nbf":1001,"exp":2000}""", LifetimeStatus.NotYetValid)]
    [TestCase("""{"exp":"2000"}""", LifetimeStatus.InvalidDate)]
    [TestCase("""{"exp":1766600000000}""", LifetimeStatus.InvalidDate)]
    [TestCase("""{"nbf":null}""", LifetimeStatus.InvalidDate)]
```

### File 21 · SignatureVerifierTests.cs — 43 cases

Use these helpers exactly:

```csharp
    private static SignatureResult Verify(string token, string key, bool base64 = false) =>
        SignatureVerifier.Verify(JwtDecoder.Decode(token), key, base64);

    private static void AssertStatus(SignatureResult result, SignatureStatus expected, string text = "") =>
        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(expected), result.Message);
            Assert.That(string.Join(" ", [result.Message, .. result.Notes]), Does.Contain(text));
        });
```

In the table, "→ Verified, `x`" means `AssertStatus(Verify(...), SignatureStatus.Verified, "x")`.

| Method | Cases | Check |
| --- | ---: | --- |
| Verifies_published_examples | 1 | `JwtIo` with `JwtIoSecret` → Verified. `RfcRs256` with `RfcRsaJwk` → Verified, `RSA 2048-bit`. `RfcEs256` with `RfcEcJwk` → Verified, `EC P-256`. |
| Verifies_samples_and_rejects_changes | 12 | `[TestCaseSource(typeof(SignatureVerifier), nameof(SignatureVerifier.Algorithms))]`. A new sample → Verified, with the algorithm name. Replacing the payload with an encoded `{"admin":true}` → Invalid. Flipping the lowest bit of the signature's last byte → Invalid. Another key (`another secret` for HS, a second sample's key otherwise) → Invalid. |
| Never_verifies_alg_none | 2 | Cases `none` and `None`. `Unsigned` with that `alg` and an empty key → Unsigned. The same token plus `AAAA`, with key `any key` → Unsigned. |
| Refuses_a_public_key_as_an_hmac_secret | 1 | For a new RSA key's SPKI PEM, `Jwk` and `ToXmlString(false)`: sign `{"alg":"HS256"}` using `SignHs256` with the UTF-8 bytes of that key text. Verifying with the same text → CannotVerify, `forge`. |
| Cannot_verify_unusual_headers | 1 | Key `k` unless stated. `Unsigned` headers: `{}` and `{"alg":5}` → CannotVerify, `no "alg"`; `{"alg":"EdDSA"}` and `{"alg":"hs256"}` → CannotVerify, `not supported`; `{"alg":"HS256"}` → Invalid, `missing`. `SignHs256([1], …)` with `{"alg":"HS256","crit":["x"]}` and key `"\u0001"` → CannotVerify, `crit`. The text `not a token` → CannotVerify. |
| Reads_base64_secrets | 1 | Secret bytes `0xfb, 0xff, 0xfe` then 32 zero bytes, header `{"alg":"HS256"}`. Base64Url text with base64 on, ordinary Base64 text with base64 on, and a JWK `{"kty":"oct","k":"…"}` → Verified. Ordinary Base64 text with base64 off → Invalid. `not base64!` with base64 on → CannotVerify, `Base64`. |
| Warns_about_the_secret | 1 | `JwtIo` with the secret plus `"\n"` → Invalid, `line break`. A token signed with `abc` and key `abc` → Verified, `weak`. `JwtIo` with a single space → KeyNeeded. |
| Reads_every_rsa_key_format | 1 | One RSA key, header `{"alg":"RS256"}`. Each → Verified: SPKI PEM; the same PEM with `"\n"` replaced by `"\\n"`; `ExportRSAPublicKeyPem`; a self-signed certificate PEM that expired a year ago (`CN=jwt-test`, expect that text); `Jwk`; `ToXmlString(false)` with `"\r\n"` before and after (`XML`); and with `private key`: `ToXmlString(true)`, `ExportPkcs8PrivateKeyPem`, `ExportRSAPrivateKeyPem`. |
| Reads_rsa_xml_written_by_hand | 1 | `RfcRs256` → Verified, using indented XML on several lines with an `<?xml version="1.0"?>` first line. Modulus is `Convert.ToBase64String` of the decoded `RfcRsaModulus`, with a line break and spaces inserted at index 100. Exponent `AQAB`. |
| Reads_ec_pem_formats | 1 | A new P-256 key signs an ES256 token with payload `{}`. SPKI PEM → Verified, `P-256`. A self-signed certificate PEM (`CN=ec-test`) → Verified, with that text. `"-----BEGIN EC PARAMETERS-----\nBggqhkjOPQMBBw==\n-----END EC PARAMETERS-----\n"` followed by `ExportECPrivateKeyPem` → Verified, `private key`. The same data signed in `Rfc3279DerSequence` format → Invalid, `must be 64 bytes`. |
| Chooses_the_jwks_key_by_kid | 1 | See below |
| Explains_unusable_keys | 18 | `RfcRs256` with each key → CannotVerify, with the expected text |
| Explains_the_wrong_curve_and_unsupported_curves | 1 | `RfcEs256` with an ES384 sample's key → CannotVerify, `needs an EC P-256 key, but this is an EC P-384 key`. With the SPKI PEM of a new key on `ECCurve.CreateFromFriendlyName("secp256k1")` → CannotVerify, `not supported`. |
| App_does_not_reference_networking_or_third_party_assemblies | 1 | Names from `typeof(JwtDecoder).Assembly.GetReferencedAssemblies()`: none starts with `System.Net`. Each starts with `System` or is `PresentationCore`, `PresentationFramework`, `WindowsBase` or `Microsoft.Win32.Registry`. |

**Chooses_the_jwks_key_by_kid.** Create two RSA keys and a JWKS with four entries: `{"kty":"OKP","crv":"Ed25519","kid":"ed","x":"AA"}`; key 1 with `kid` "one", `use` "sig" and `alg` "RS256"; key 2 with `kid` "two"; key 2 with `kid` "enc" and `use` "enc". Build the last three with `Jwk(rsa, extra)`, where `extra` starts with a comma. Every token is signed RS256 by **key 2**, with the `kid` shown:

| Token `kid` | Expected |
| --- | --- |
| two | Verified, `kid "two"` |
| one | Invalid |
| three | CannotVerify, `"three"` |
| ed | CannotVerify, `OKP` |
| enc | CannotVerify, `not for signatures` |
| not present | Verified, `kid "two"` |

Use these cases exactly for `Explains_unusable_keys(string key, string expected)`:

```csharp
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
```

### File 22 · WindowTests.cs — 5 cases

These drive the real window without showing it. Never use the real clipboard. Use this setup exactly. WPF allows only one `Application` per process, so it is shared by the whole class:

```csharp
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace CustomJwt.Tests;

/// <summary>Drives the real window without showing it.</summary>
[Apartment(ApartmentState.STA)]
public class WindowTests
{
    private App _app = null!;
    private MainWindow _window = null!;

    // WPF allows one Application per process.
    [OneTimeSetUp]
    public void StartApp()
    {
        _app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        _app.InitializeComponent();
        _app.SetTheme(dark: false);
    }

    [OneTimeTearDown]
    public void StopApp() => _app.Shutdown();

    [SetUp]
    public void Open() => _window = new MainWindow();

    [TearDown]
    public void Close() => _window.Close();

    private T Find<T>(string name) => (T)_window.FindName(name);

    private string Status(string name) => Find<TextBlock>(name).Text;

    private static string Text(RichTextBox box) => new TextRange(box.Document.ContentStart, box.Document.ContentEnd).Text.Trim();

    private void EnterToken(string token)
    {
        var box = Find<RichTextBox>("TokenBox");
        box.SelectAll();
        box.Selection.Text = token;
    }

    // The five tests go here.
}
```

| Method | Check |
| --- | --- |
| Decodes_and_verifies | Enter `JwtIo`. SignatureSummary contains `not checked`. Set KeyBox to `JwtIoSecret`. TokenBox text equals `JwtIo`, PayloadBox contains `John Doe`, SignatureSummary starts with `✓`, SignatureStatusText contains `HS256`, PayloadClaims has 4 items. Set KeyBox to `wrong`. SignatureSummary starts with `✗`. |
| Clearing_the_token_clears_the_results | Enter `JwtIo`, then an empty string. PayloadBox text, SignatureSummary and the PayloadClaims items are empty. |
| Editing_keeps_the_caret_in_place | Enter `aaa.bbb.ccc`. Set CaretPosition to the ContentStart of the first paragraph's third inline (index 2), then call `box.CaretPosition.InsertTextInRun("X")`. The text is `aaa.Xbbb.ccc`. The text before the caret has a length from 4 to 5. |
| Switching_theme_keeps_the_token | Enter `JwtIo`. Raise `Button.ClickEvent` on ThemeButton: its Content becomes `Light theme`. Raise it again: `Dark theme`. TokenBox text still equals `JwtIo`. |
| Pasting_keeps_only_the_token | Create a `DataObject` with UnicodeText `Authorization: Bearer `, then `JwtIo` with `"\r\n"` inserted at index 60, then `"\r\n"`, and also some Html. Raise `new DataObjectPastingEventArgs(data, false, DataFormats.Html)` on TokenBox. FormatToApply is `DataFormats.UnicodeText`, and the event's DataObject returns exactly `JwtIo` for that format. |

## 11. Building, for the user only

Open **Terminal → New Terminal** in VS Code, in the `CustomJwt` folder that contains `src`. Run one command at a time. No admin rights are needed.

The `dotnet` command sends usage data to Microsoft by default. To turn that off for the open terminal, first run:

```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
```

**Checkpoint 1, after file 09.** The logic compiles, before any window exists:

```powershell
dotnet build src/CustomJwt -p:OutputType=Library
```

**Checkpoint 2, after file 16.** Build the app, then start it:

```powershell
dotnet build src/CustomJwt -c Release
```

```powershell
.\src\CustomJwt\bin\Release\net10.0-windows\CustomJwt.exe
```

Choose **Generate example → RS256**. Expect three lines starting with `✓` under the token. Then switch the theme.

**Checkpoint 3, after file 22.** This needs access to a NuGet feed. Expect 76 passed and 0 failed:

```powershell
dotnet test
```

### If something fails

Paste the first error into the chat, with its file name, line number and code. Never paste real tokens, secrets or private keys.

| Symptom | Check first |
| --- | --- |
| `MemoryStream` or `StringReader` not found | Add `using System.IO;` to that file |
| CS5001, no Main method, at checkpoint 1 | The `-p:OutputType=Library` part of the command is missing |
| MC1002 or BG1003 at checkpoint 1 | `App.xaml` already exists. Checkpoint 1 only works before file 13. Continue to checkpoint 2 instead. |
| `InitializeComponent` or a control name not found | The `x:Class`, or an `x:Name` in MainWindow.xaml, differs from section 8 |
| WPF0001 error on `ThemeMode` | The `NoWarn` line is missing from file 01 |
| Crash or "tree walk is in progress" when switching theme | `OnTokenChanged` must compare `TokenText` with `_coloredText`, as in section 9 |
| Only Verifies_published_examples fails | A long value in TestTokens.cs was changed. Copy file 19 from section 10 again. |
| Many message tests fail | Compare the message texts with sections 4 to 7. Fix the app, not the tests. |
| NuGet packages cannot be restored | The app does not need them. Skip checkpoint 3 and use the manual checks in section 13. |

## 12. File 23 · README.md

Write a short guide for users and administrators. Put it in a fence longer than any fence inside it. Cover:

1. **What it is:** an offline JWT decoder and signature verifier, with the supported algorithms.
2. **Build and run:** the commands for checkpoints 2 and 3. Say that only the tests need NuGet, and how to turn off `dotnet` telemetry.
3. **Keys:** a table of accepted formats per algorithm family. JWKS keys are chosen by `kid`. Certificates only supply a key: expiry, issuer and revocation are not checked.
4. **What the result means:** "verified" means the token matches the pasted key. Issuer and audience are not checked, and expiry is shown separately. List the security rules from section 6. Encrypted tokens (JWE) and EdDSA are not supported.
5. **Information for IT and security teams:** a table saying the app opens no network connections, writes no files, reads one registry value (`AppsUseLightTheme`) and writes none, runs as the normal user, has no background activity, uses the clipboard only on paste or Copy, and has no third-party code. WPF itself may load some `System.Net` DLLs from .NET. The files to approve are `CustomJwt.exe` and `CustomJwt.dll`, both unsigned.
6. **Code:** what each folder contains.

## 13. Final review

After file 23, wait for `Next`. Then review the text that is still visible in the chat and list any differences by path. Say which files are no longer visible. Keep this separate from results the user reports, and don't claim anything was built or tested.

- All 23 paths exist, with the namespaces in section 2 and the types in section 3.
- XAML names and handlers match the code-behind and the tests.
- The security rules and the order of checks in section 6 are followed.
- The test files have 28, 43 and 5 cases.
- The app project has no PackageReference and no networking, file-writing or P/Invoke code.

### Manual checks for the user

- [ ] `dotnet test` reports 76 passed, or the tests could not be run because of NuGet or policy.
- [ ] Each entry in **Generate example** except `none` shows `✓ Signature verified.` The entry `none` shows `✗ Not signed.`
- [ ] Changing one character in the middle of the signature shows `✗ Invalid signature.`
- [ ] A test token verifies with its `<RSAKeyValue>` XML public key, if you have one.
- [ ] Both themes are readable, and switching keeps the token.
- [ ] Pasting `Bearer` and a token keeps only the token.
