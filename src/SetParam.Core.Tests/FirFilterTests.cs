using SetParam.Core.Audio;
using SetParam.Core.Dsp;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class FirFilterTests
{
    [Fact]
    public void ParseCoefficients_ReadsOneNumberPerLine()
    {
        var text = "1.371326512584962e-03\r\n1.970953739490279e-03\n-1.098800516634025e-01\n";

        var coefficients = FirFilter.ParseCoefficients(text);

        Assert.Equal(3, coefficients.Length);
        Assert.Equal(1.371326512584962e-03, coefficients[0], 15);
        Assert.Equal(-1.098800516634025e-01, coefficients[2], 15);
    }

    [Fact]
    public void ParseCoefficients_EmptyText_ReturnsEmpty()
    {
        Assert.Empty(FirFilter.ParseCoefficients(""));
        Assert.Empty(FirFilter.ParseCoefficients("   \r\n\t"));
        Assert.Empty(FirFilter.ParseCoefficients(null));
    }

    [Fact]
    public void ParseCoefficients_RejectsNonNumericToken()
    {
        Assert.Throws<FormatException>(() => FirFilter.ParseCoefficients("0.5\nnot-a-number\n"));
    }

    [Fact]
    public void LoadCoefficients_ReadsFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-fir-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "lpf.txt");
        try
        {
            File.WriteAllText(path, "0.25\n0.5\n0.25\n");

            var coefficients = FirFilter.LoadCoefficients(path);
            Assert.Equal(new[] { 0.25, 0.5, 0.25 }, coefficients);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Apply_LowPassAveragesNeighbours_AndZeroPadsTheStart()
    {
        float[] samples = [1f, 1f, 1f, 1f];

        var filtered = FirFilter.Apply(samples.AsSpan(), [0.5, 0.5]);

        Assert.Equal(new[] { 0.5f, 1f, 1f, 1f }, filtered);
    }

    [Fact]
    public void Apply_HighPassRemovesConstantComponent()
    {
        float[] samples = [100f, 100f, 100f, 100f];

        var filtered = FirFilter.Apply(samples.AsSpan(), [1.0, -1.0]);

        Assert.Equal(100f, filtered[0], 4);
        Assert.Equal(0f, filtered[1], 4);
        Assert.Equal(0f, filtered[2], 4);
        Assert.Equal(0f, filtered[3], 4);
    }

    [Fact]
    public void Apply_WavData_FiltersEachChannelIndependently()
    {
        // 左声道常数 100，右声道 0；高通后左声道只剩第一帧。
        const int rate = 8000;
        float[] samples = [100f, 0f, 100f, 0f, 100f, 0f, 100f, 0f];
        var wav = new WavData(rate, 2, 4, samples, WavEncoding.Lin16);

        var filtered = FirFilter.Apply(wav, [1.0, -1.0]);

        Assert.Equal(2, filtered.Channels);
        Assert.Equal(4, filtered.FrameCount);
        Assert.Equal(100f, filtered.Samples[0], 4);
        Assert.Equal(0f, filtered.Samples[2], 4);
        Assert.Equal(0f, filtered.Samples[1], 4);
        Assert.Equal(0f, filtered.Samples[3], 4);
    }

    [Fact]
    public void Apply_EmptyCoefficients_ReturnsCopy()
    {
        float[] samples = [1f, 2f, 3f];

        var filtered = FirFilter.Apply(samples.AsSpan(), []);

        Assert.Equal(samples, filtered);
        Assert.NotSame(samples, filtered);
    }
}
