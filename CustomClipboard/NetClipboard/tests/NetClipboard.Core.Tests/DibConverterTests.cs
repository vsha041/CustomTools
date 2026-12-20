using System.Buffers.Binary;
using NetClipboard.Core;

namespace NetClipboard.Core.Tests;

public class DibConverterTests
{
    [Test]
    public void ToBmpFile_24Bit_PixelsStartAfterHeaders()
    {
        var dib = TestData.Dib(4, 2);

        var bmp = DibConverter.ToBmpFile(dib)!;

        Assert.Multiple(() =>
        {
            Assert.That(bmp[0], Is.EqualTo((byte)'B'));
            Assert.That(bmp[1], Is.EqualTo((byte)'M'));
            Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(bmp.AsSpan(2)), Is.EqualTo((uint)bmp.Length));
            Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(bmp.AsSpan(10)), Is.EqualTo(14u + 40u));
            Assert.That(bmp.AsSpan(14).ToArray(), Is.EqualTo(dib));
        });
    }

    [Test]
    public void ToBmpFile_8Bit_IncludesColorTable()
    {
        var bmp = DibConverter.ToBmpFile(TestData.Dib(4, 4, bitCount: 8))!;

        Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(bmp.AsSpan(10)), Is.EqualTo(14u + 40u + 256u * 4));
    }

    [Test]
    public void ToBmpFile_BitFields_IncludesMasks()
    {
        var bmp = DibConverter.ToBmpFile(TestData.Dib(2, 2, bitCount: 32, compression: 3))!;

        Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(bmp.AsSpan(10)), Is.EqualTo(14u + 40u + 12u));
    }

    [Test]
    public void ToBmpFile_RejectsShortData()
    {
        Assert.That(DibConverter.ToBmpFile(new byte[10]), Is.Null);
    }
}
