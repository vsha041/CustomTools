using System.Security.Cryptography;
using System.Text;
using NetClipboardV2.Core;

namespace NetClipboardV2.Tests;

public class ClipCipherTests
{
    private static readonly byte[] Data = Encoding.UTF8.GetBytes("some secret text");

    private readonly ClipCipher _cipher = new(ClipCipher.CreateKey());

    [Test]
    public void EncryptThenDecrypt_ReturnsTheOriginal()
    {
        Assert.That(_cipher.Decrypt(_cipher.Encrypt(Data, "Text:1"), "Text:1"), Is.EqualTo(Data));
        Assert.That(_cipher.Decrypt(_cipher.Encrypt([], "Text:1"), "Text:1"), Is.Empty);
    }

    [Test]
    public void Encrypt_SameDataTwiceGivesDifferentResults()
    {
        var first = _cipher.Encrypt(Data, "Text:1");
        var second = _cipher.Encrypt(Data, "Text:1");

        Assert.Multiple(() =>
        {
            Assert.That(first[..12], Is.Not.EqualTo(second[..12]), "the nonce must be new every time");
            Assert.That(first[28..], Is.Not.EqualTo(second[28..]));
        });
    }

    [TestCase(0, TestName = "Decrypt_RejectsChangedNonce")]
    [TestCase(12, TestName = "Decrypt_RejectsChangedTag")]
    [TestCase(28, TestName = "Decrypt_RejectsChangedData")]
    public void Decrypt_RejectsChangedByte(int index)
    {
        var encrypted = _cipher.Encrypt(Data, "Text:1");
        encrypted[index] ^= 1;

        Assert.That(() => _cipher.Decrypt(encrypted, "Text:1"), Throws.InstanceOf<CryptographicException>());
    }

    [Test]
    public void Decrypt_RejectsOtherContextOtherKeyAndShortValue()
    {
        var encrypted = _cipher.Encrypt(Data, "Text:1");
        var otherKey = new ClipCipher(ClipCipher.CreateKey());

        Assert.Multiple(() =>
        {
            Assert.That(() => _cipher.Decrypt(encrypted, "Text:2"), Throws.InstanceOf<CryptographicException>());
            Assert.That(() => otherKey.Decrypt(encrypted, "Text:1"), Throws.InstanceOf<CryptographicException>());
            Assert.That(() => _cipher.Decrypt(encrypted[..27], "Text:1"), Throws.InstanceOf<CryptographicException>());
        });
    }

    [Test]
    public void KeyedHash_DependsOnTheKey()
    {
        var otherKey = new ClipCipher(ClipCipher.CreateKey());

        var hash = _cipher.KeyedHash("ABC");

        Assert.That(_cipher.KeyedHash("ABC"), Is.EqualTo(hash));
        Assert.That(otherKey.KeyedHash("ABC"), Is.Not.EqualTo(hash));
    }

    [Test]
    public void DpapiKeyProtector_UnlocksItsOwnKeyAndRejectsDamage()
    {
        var protector = new DpapiKeyProtector();
        var key = ClipCipher.CreateKey();

        var protectedKey = protector.Protect(key);

        Assert.That(protectedKey, Is.Not.EqualTo(key));
        Assert.That(protector.Unprotect(protectedKey), Is.EqualTo(key));
        protectedKey[^1] ^= 1;
        Assert.That(() => protector.Unprotect(protectedKey), Throws.InstanceOf<CryptographicException>());
    }
}
