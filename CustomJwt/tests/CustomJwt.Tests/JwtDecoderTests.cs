using System.Text.Json;
using CustomJwt.Jwt;

namespace CustomJwt.Tests;

public class JwtDecoderTests
{
    [Test]
    public void Decodes_header_and_payload()
    {
        var token = JwtDecoder.Decode(TestTokens.JwtIo);

        Assert.Multiple(() =>
        {
            Assert.That(token.Error, Is.Null);
            Assert.That(token.Algorithm, Is.EqualTo("HS256"));
            Assert.That(token.Payload.GetString("name"), Is.EqualTo("John Doe"));
            Assert.That(token.Header.Json.ReplaceLineEndings("\n"), Is.EqualTo("{\n  \"alg\": \"HS256\",\n  \"typ\": \"JWT\"\n}"));
        });
    }

    [TestCase("Bearer {0}")]
    [TestCase("Authorization: bearer {0}\r\n")]
    [TestCase("  \"{0}\"  ")]
    public void Ignores_text_copied_with_the_token(string format) =>
        Assert.That(JwtDecoder.Normalize(string.Format(format, TestTokens.JwtIo)), Is.EqualTo(TestTokens.JwtIo));

    [Test]
    public void Ignores_line_wrapping() =>
        Assert.That(JwtDecoder.Decode(TestTokens.JwtIo.Insert(50, "\r\n  ")).Error, Is.Null);

    [Test]
    public void Shows_numbers_and_characters_as_written()
    {
        var token = JwtDecoder.Decode(TestTokens.Unsigned("""{"alg":"none"}""", """{"n":1.50,"big":12345678901234567890123,"t":"é+<日本"}"""));

        Assert.That(token.Payload.Json, Does.Contain("1.50").And.Contain("12345678901234567890123").And.Contain("é+<日本"));
    }

    [TestCase("", "header is empty")]
    [TestCase("abc", "3 parts")]
    [TestCase("a.b.c.d", "3 parts")]
    [TestCase("a.b.c.d.e", "encrypted token")]
    [TestCase("e30=.e30.", "header is not valid Base64URL")]
    [TestCase("e30.e3+0.", "payload is not valid Base64URL")]
    [TestCase("e30.W10.", "payload is not a JSON object")]
    [TestCase("e30.e30.a", "signature is not valid Base64URL")]
    [TestCase("e30.e30.é", "signature is not valid Base64URL")]
    public void Explains_what_is_wrong(string input, string expected)
    {
        var token = JwtDecoder.Decode(input);
        Assert.That($"{token.Error} {token.Header.Error}", Does.Contain(expected));
    }

    [Test]
    public void Reports_bad_json_and_bad_utf8_without_throwing()
    {
        Assert.Multiple(() =>
        {
            Assert.That(JwtDecoder.Decode(TestTokens.Unsigned("{", "{}")).Header.Error, Does.Contain("not valid JSON"));
            Assert.That(JwtDecoder.Decode("""e30.eyJhIjoi_yJ9.""").Payload.Error, Does.Contain("not valid JSON"));
            Assert.That(JwtDecoder.Decode(TestTokens.Unsigned("{}", """{"a":"\ud800"}""")).Payload.Error, Does.Contain("not valid JSON"));
            Assert.That(JwtDecoder.Decode(TestTokens.Unsigned("{}", """{"\ud800":1}""")).Payload.Error, Does.Contain("not valid JSON"));
            Assert.That(JwtDecoder.Decode(TestTokens.Unsigned("{}", new string('[', 5000))).Payload.Error, Does.Contain("not valid JSON"));
        });
    }

    [Test]
    public void Still_shows_the_header_when_the_payload_is_damaged()
    {
        var token = JwtDecoder.Decode("eyJhbGciOiJIUzI1NiJ9.!!.");
        Assert.That(token.Header.GetString("alg"), Is.EqualTo("HS256"));
    }

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement;

    [Test]
    public void Describes_dates_in_local_time_and_utc()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(13), "test", "test");
        var row = Claims.DescribePayload(Json("""{"iat":1516239022}"""), zone).Single();

        Assert.That(row.Value, Is.EqualTo("1516239022\nThu 18 Jan 2018 14:30:22 +13:00 local\nThu 18 Jan 2018 01:30:22 UTC"));
    }

    [Test]
    public void Describes_other_claims()
    {
        var rows = Claims.DescribePayload(Json("""{"aud":["a","b"],"mine":null,"exp":1e300}"""), TimeZoneInfo.Utc);

        Assert.Multiple(() =>
        {
            Assert.That(rows[0].Value, Is.EqualTo("""["a","b"]"""));
            Assert.That(rows[1].Description, Is.EqualTo("Custom claim"));
            Assert.That(rows[2].Value, Does.Contain("Not a valid date"));
        });
    }

    [TestCase("""{}""", LifetimeStatus.NoExpiry)]
    [TestCase("""{"exp":1001}""", LifetimeStatus.Active)]
    [TestCase("""{"exp":1000}""", LifetimeStatus.Expired)]
    [TestCase("""{"exp":1000.5}""", LifetimeStatus.Active)]
    [TestCase("""{"nbf":1000}""", LifetimeStatus.NoExpiry)]
    [TestCase("""{"nbf":1001,"exp":2000}""", LifetimeStatus.NotYetValid)]
    [TestCase("""{"exp":"2000"}""", LifetimeStatus.InvalidDate)]
    [TestCase("""{"exp":1766600000000}""", LifetimeStatus.InvalidDate)]
    [TestCase("""{"nbf":null}""", LifetimeStatus.InvalidDate)]
    public void Evaluates_lifetime(string payload, LifetimeStatus expected) =>
        Assert.That(TokenLifetime.Evaluate(Json(payload), DateTimeOffset.FromUnixTimeSeconds(1000)).Status, Is.EqualTo(expected));
}
