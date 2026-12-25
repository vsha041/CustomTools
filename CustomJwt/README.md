# CustomJwt

An offline JWT decoder and signature verifier for Windows (WPF, .NET 10).

- Decodes the header and payload, with a claims breakdown and dates in local time and UTC.
- Verifies HS256/384/512, RS256/384/512, ES256/384/512 and PS256/384/512 signatures.
- Shows separately whether the token is well formed, whether its signature is valid and whether it has expired.
- Generates example tokens for each algorithm. Light and dark themes.

## Build and run

Needs the .NET 10 SDK. No admin rights are needed.

```powershell
dotnet build src/CustomJwt -c Release
```

```powershell
.\src\CustomJwt\bin\Release\net10.0-windows\CustomJwt.exe
```

The app has no NuGet packages. Only the test project does, so running the tests needs access to a NuGet feed:

```powershell
dotnet test
```

The `dotnet` command itself sends usage data to Microsoft by default. To turn that off, set the environment variable
`DOTNET_CLI_TELEMETRY_OPTOUT` to `1` before building. This is about the SDK, not this app.

## Keys

Paste the key into the box at the bottom right. Its format is detected automatically.

| Token algorithm | Accepted keys |
| --- | --- |
| HS | Shared secret as text, or as Base64URL/Base64 with **Secret is Base64** ticked. Also a JWK with `"kty":"oct"`. |
| RS, PS | RSA key as PEM, PEM certificate, JWK, JWKS or `<RSAKeyValue>` XML |
| ES | EC key (P-256, P-384 or P-521) as PEM, PEM certificate, JWK or JWKS |

- With a JWKS, the token's `kid` chooses the key. If the token has no `kid`, every suitable key is tried.
- A certificate only supplies its public key. Its expiry, issuer and revocation are **not** checked.
- A private key also works, but the app tells you that only the public key is needed.

## What the result means

"Signature verified" means the token was signed with the key you pasted and has not been changed since. It does not
check the issuer or audience, and expiry is shown on its own line.

For safety, the app:

- never shows a token with `alg` "none" as verified
- refuses to use a public key as an HS secret, which is a known way to forge tokens
- ignores keys and links inside the token (`jwk`, `jku`, `x5c`, `x5u`), because whoever made the token chose them
- does not verify tokens with a `crit` header, because it supports no critical extensions

Encrypted tokens (JWE, five parts) and EdDSA signatures are not supported.

## Information for IT and security teams

| Topic | Behaviour |
| --- | --- |
| Network | The app has no networking code and opens no connections. WPF itself may load some `System.Net` DLLs from .NET. |
| Files | Writes none. No settings, history or logs. |
| Registry | Reads one value, `AppsUseLightTheme`, to choose the starting theme. Writes nothing. |
| Permissions | Runs as the normal user (`asInvoker`). Never asks for admin. |
| Background activity | None: no service, startup entry, tray icon, keyboard hook or child process. |
| Clipboard | Used only when you paste, or press Copy. |
| Third-party code | None. The app uses only .NET and Windows. |
| Files to approve | `CustomJwt.exe` and `CustomJwt.dll`. Both are unsigned. |

An allowlisting product such as Airlock can block any program that has not been approved, including one built on the
same PC. If that happens, ask your administrators to approve the app. A rebuild can change the file hashes, so approval
by hash may need repeating after each build.

## Code

| Path | Contents |
| --- | --- |
| `src/CustomJwt/Jwt` | Decoding, key reading, verification, claims, expiry and examples. No UI code. |
| `src/CustomJwt/MainWindow.xaml(.cs)` | The window |
| `src/CustomJwt/Themes` | Text colours for each theme |
| `tests/CustomJwt.Tests` | NUnit tests, including the published jwt.io and RFC 7515 examples |
