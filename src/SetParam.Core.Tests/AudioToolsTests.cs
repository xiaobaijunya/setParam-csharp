using SetParam.Core.Audio;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class AudioToolsTests
{
    [Fact]
    public void RemoveDc_ConstantOffsetDecaysTowardsZero()
    {
        var samples = new float[2000];
        Array.Fill(samples, 1000f);
        var wav = new WavData(44100, 1, samples.Length, samples, WavEncoding.Lin16);

        AudioTools.RemoveDc(wav);

        Assert.InRange(wav.Samples[0], 980f, 1000f);
        Assert.InRange(wav.Samples[^1], -1f, 1f);
        Assert.InRange(wav.MaxSample, -1f, 1000f);
    }

    [Fact]
    public void ConvertToMono_AveragesChannels()
    {
        var samples = new float[] { 100, 300, 200, 400 };
        var wav = new WavData(44100, 2, 2, samples, WavEncoding.Lin16);

        var mono = AudioTools.ConvertToMono(wav);

        Assert.Equal(1, mono.Channels);
        Assert.Equal(2, mono.FrameCount);
        Assert.Equal(200f, mono.Samples[0]);
        Assert.Equal(300f, mono.Samples[1]);
    }

    [Fact]
    public void FindUpwardZeroCrossing_UsesCrossingBeforeMaximum()
    {
        var samples = new float[] { -1, -1, 1, 5, 2, -1, -1, 1 };
        var wav = new WavData(44100, 1, samples.Length, samples, WavEncoding.Lin16);

        var index = AudioTools.FindUpwardZeroCrossing(wav, 4, 4);

        Assert.Equal(1, index);
    }

    [Fact]
    public void FindUpwardZeroCrossing_EmptyWavReturnsZero()
    {
        var wav = new WavData(44100, 1, 0, [], WavEncoding.Lin16);

        Assert.Equal(0, AudioTools.FindUpwardZeroCrossing(wav, 10, 5));
    }

    [Fact]
    public void Trim_EmptyWavReturnsEmptyInsteadOfThrowing()
    {
        var wav = new WavData(44100, 1, 0, [], WavEncoding.Lin16);

        var trimmed = AudioTools.Trim(wav, 0, 10);

        Assert.Equal(0, trimmed.FrameCount);
        Assert.Empty(trimmed.Samples);
    }

    [Fact]
    public void WavWriter_RoundTripsPcm16()
    {
        var samples = new short[] { 0, 1000, -1000, short.MaxValue, short.MinValue };
        var original = WavDecoder.Parse(WavTestData.Pcm16(samples));
        var path = Path.Combine(Path.GetTempPath(), $"setparam-wav-{Guid.NewGuid():N}.wav");
        try
        {
            WavWriter.Write(original, path);
            var round = WavDecoder.Read(path);
            Assert.Equal(original.SampleRate, round.SampleRate);
            Assert.Equal(original.Channels, round.Channels);
            Assert.Equal(original.FrameCount, round.FrameCount);
            Assert.Equal(original.Samples, round.Samples);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
