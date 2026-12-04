using System.Buffers.Binary;
using System.Text;
using SetParam.Core.Audio;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class WavWriterTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), $"setparam-wav-{Guid.NewGuid():N}.wav");

    [Theory]
    [InlineData(WavEncoding.Lin16, 1000f, (short)1000)]
    [InlineData(WavEncoding.Lin24, 256000f, (short)1000)]
    [InlineData(WavEncoding.Lin32, 65536000f, (short)1000)]
    [InlineData(WavEncoding.Float, 0.030517578f, (short)1000)] // 1000/32767
    public void WritePcm16_ScalesByEncoding(WavEncoding encoding, float sample, short expected)
    {
        var wav = new WavData(44100, 1, 1, [sample], encoding);
        var path = TempPath();
        try
        {
            WavWriter.WritePcm16(wav, 0, 1, path);
            var round = WavDecoder.Read(path);
            Assert.Equal(1, round.FrameCount);
            Assert.Equal(16, round.BitDepth);
            Assert.Equal(expected, round.Samples[0]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(WavEncoding.Lin24, -8388608f, (short)-32768)] // 24-bit 负满幅 ÷256
    [InlineData(WavEncoding.Lin32, -2147483648f, (short)-32768)]
    [InlineData(WavEncoding.Float, 2.0f, (short)32767)] // 超幅 float 被 clamp
    [InlineData(WavEncoding.Float, -2.0f, (short)-32768)]
    public void WritePcm16_ClampsAfterScaling(WavEncoding encoding, float sample, short expected)
    {
        var wav = new WavData(44100, 1, 1, [sample], encoding);
        var path = TempPath();
        try
        {
            WavWriter.WritePcm16(wav, 0, 1, path);
            Assert.Equal(expected, WavDecoder.Read(path).Samples[0]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Write_RoundTripsFloat64()
    {
        var original = ParseFloat64([0.25, -0.5, 1.0 / 3.0]);
        var path = TempPath();
        try
        {
            WavWriter.Write(original, path);
            var bytes = File.ReadAllBytes(path);
            // fmt 块里的位深字段应为 64。
            Assert.Equal(64, BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(34)));
            var round = WavDecoder.Read(path);
            Assert.Equal(WavEncoding.Float, round.Encoding);
            Assert.Equal(64, round.BitDepth);
            Assert.Equal(original.Samples, round.Samples);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Write_PadsOddDataChunkToEvenLength()
    {
        var wav = new WavData(44100, 1, 3, [1f, 2f, 3f], WavEncoding.Lin8Offset, 8);
        var path = TempPath();
        try
        {
            WavWriter.Write(wav, path);
            var bytes = File.ReadAllBytes(path);
            Assert.Equal(48, bytes.Length); // 44 + 3 data + 1 pad
            Assert.Equal(40, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4))); // 36 + 3 + 1
            Assert.Equal(3, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(40))); // data 长度不含 pad
            Assert.Equal(0, bytes[^1]);

            var round = WavDecoder.Read(path);
            Assert.Equal(3, round.FrameCount);
            Assert.Equal(wav.Samples, round.Samples);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static WavData ParseFloat64(double[] samples)
    {
        var dataLength = samples.Length * 8;
        var bytes = new byte[44 + dataLength];
        Encoding.ASCII.GetBytes("RIFF").CopyTo(bytes, 0);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), 36 + dataLength);
        Encoding.ASCII.GetBytes("WAVE").CopyTo(bytes, 8);
        Encoding.ASCII.GetBytes("fmt ").CopyTo(bytes, 12);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(20), 3); // IEEE float
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(22), 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(24), 44100);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28), 44100 * 8);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(32), 8);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(34), 64);
        Encoding.ASCII.GetBytes("data").CopyTo(bytes, 36);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(40), dataLength);
        for (var i = 0; i < samples.Length; i++)
        {
            BinaryPrimitives.WriteDoubleLittleEndian(bytes.AsSpan(44 + (i * 8)), samples[i]);
        }

        return WavDecoder.Parse(bytes);
    }
}
