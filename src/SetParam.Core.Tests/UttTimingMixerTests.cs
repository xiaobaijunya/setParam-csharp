using SetParam.Core.Audio;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class UttTimingMixerTests
{
    [Fact]
    public void Build_ProducesClicksAndVoice()
    {
        const int rate = 44100;
        var samples = new float[rate];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = (float)(5000 * Math.Sin(2 * Math.PI * 440 * i / rate));
        }

        var source = new WavData(rate, 1, samples.Length, samples, WavEncoding.Lin16);
        var mixed = UttTimingMixer.Build(source, 0.2, 0.8, 0.3, 3, 120, 0.5);

        Assert.Equal(1, mixed.Channels);
        Assert.True(mixed.FrameCount > rate * 2);
        Assert.True(mixed.Samples[10] != 0);
    }
}
