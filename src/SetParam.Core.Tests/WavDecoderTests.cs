using SetParam.Core.Audio;

namespace SetParam.Core.Tests;

public class WavDecoderTests
{
    [Fact]
    public void DecodesPcm16Mono()
    {
        var bytes = WavTestData.Pcm16([0, 100, -100, 32767, -32768], sampleRate: 44100);

        var wav = WavDecoder.Parse(bytes);

        Assert.Equal(44100, wav.SampleRate);
        Assert.Equal(1, wav.Channels);
        Assert.Equal(5, wav.FrameCount);
        Assert.Equal(new float[] { 0f, 100f, -100f, 32767f, -32768f }, wav.Samples);
        Assert.Equal(32767f, wav.MaxSample);
        Assert.Equal(-32768f, wav.MinSample);
    }

    [Fact]
    public void DecodesPcm16StereoInterleaved()
    {
        var bytes = WavTestData.Pcm16([100, -100, 200, -200], channels: 2);

        var wav = WavDecoder.Parse(bytes);

        Assert.Equal(2, wav.Channels);
        Assert.Equal(2, wav.FrameCount);
        Assert.Equal(new float[] { 100f, -100f, 200f, -200f }, wav.Samples);
    }

    [Fact]
    public void RejectsNonWav()
    {
        Assert.Throws<InvalidDataException>(() => WavDecoder.Parse("not a wav"u8));
    }
}
