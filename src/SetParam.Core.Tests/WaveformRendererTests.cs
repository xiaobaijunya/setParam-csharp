using SetParam.Core.Audio;
using SetParam.Core.Dsp;

namespace SetParam.Core.Tests;

public class WaveformRendererTests
{
    [Fact]
    public void ComputeColumns_MatchesSnackColumnRanges()
    {
        var samples = new short[] { 0, 100, -100, 200, -200, 300, -300, 400, -400, 500 };
        var wav = WavDecoder.Parse(WavTestData.Pcm16(samples));

        var columns = WaveformRenderer.ComputeColumns(wav, width: 5, startSample: 0, endSample: 9, limit: 0, out _, out _);

        // fraq = 9/5 = 1.8；每列 stop 含端点，且 y0/y1 顺序按上一列 y1 抉择。
        Assert.Equal(new WaveformColumn(0f, 100f), columns[0]);
        Assert.Equal(new WaveformColumn(200f, -100f), columns[1]);
        Assert.Equal(new WaveformColumn(300f, -200f), columns[2]);
        Assert.Equal(new WaveformColumn(400f, -300f), columns[3]);
        Assert.Equal(new WaveformColumn(500f, -400f), columns[4]);
    }

    [Fact]
    public void ComputeColumns_StopZeroQuirkReturnsZero()
    {
        // fraq < 1 时第 0 列的 stop 为 0，Snack 会直接返回 0/0。
        var wav = WavDecoder.Parse(WavTestData.Pcm16([1000, 2000, 3000]));

        var columns = WaveformRenderer.ComputeColumns(wav, width: 10, startSample: 0, endSample: 2, limit: 0, out _, out _);

        Assert.Equal(new WaveformColumn(0f, 0f), columns[0]);
    }

    [Fact]
    public void Silence_DrawsOnlyZeroLine()
    {
        var wav = WavDecoder.Parse(WavTestData.Pcm16(new short[100]));
        var result = WaveformRenderer.Render(wav, new WaveformRenderOptions
        {
            Width = 20,
            Height = 10,
            Limit = 0,
            Background = 0xFFFFFFFF,
            WaveColor = 0xFF000000,
            ZeroLineColor = 0xFF000000,
        });

        for (var y = 0; y < 10; y++)
        {
            for (var x = 0; x < 20; x++)
            {
                var expected = y == 5 ? 0xFF000000u : 0xFFFFFFFFu;
                Assert.Equal(expected, GetPixel(result, x, y));
            }
        }
    }

    [Fact]
    public void FullScale_UsesFixedLimitAndHeightMinusTwo()
    {
        var wav = WavDecoder.Parse(WavTestData.Pcm16(AlternatingFullScale(100)));
        var result = WaveformRenderer.Render(wav, new WaveformRenderOptions
        {
            Width = 10,
            Height = 100,
            Limit = 32768,
            DrawZeroLine = false,
        });

        // scale = 2*32768/(100-2) = 668.7347；y(32767)=1，y(-32768)=99。
        for (var x = 0; x < 10; x++)
        {
            Assert.Equal(0xFFFFFFFFu, GetPixel(result, x, 0));
            Assert.Equal(0xFF000000u, GetPixel(result, x, 1));
            Assert.Equal(0xFF000000u, GetPixel(result, x, 99));
        }
    }

    [Fact]
    public void Stereo_MixChannelsAverages()
    {
        var wav = WavDecoder.Parse(WavTestData.Pcm16(
            [1000, 3000, -1000, -3000, 1000, 3000, -1000, -3000],
            channels: 2));

        var columns = WaveformRenderer.ComputeColumns(wav, width: 2, startSample: 0, endSample: 3, limit: 0, out _, out _);

        Assert.Equal(new WaveformColumn(-2000f, 2000f), columns[0]);
        Assert.Equal(new WaveformColumn(2000f, -2000f), columns[1]);
    }

    [Fact]
    public void RightStub_IsDrawnOnePixelRightOfY1()
    {
        var wav = WavDecoder.Parse(WavTestData.Pcm16(AlternatingFullScale(100)));
        var result = WaveformRenderer.Render(wav, new WaveformRenderOptions
        {
            Width = 10,
            Height = 100,
            Limit = 32768,
            DrawZeroLine = false,
        });

        // 第一列 y1 是 wtop（y=1），其余列 y1 是 wbot（y=99）；第三点落在 (x+1, y1)。
        Assert.Equal(0xFF000000u, GetPixel(result, 1, 1));
        for (var x = 1; x < 9; x++)
        {
            Assert.Equal(0xFF000000u, GetPixel(result, x + 1, 99));
        }
    }

    private static short[] AlternatingFullScale(int count)
    {
        var samples = new short[count];
        for (var i = 0; i < count; i++)
        {
            samples[i] = i % 2 == 0 ? (short)32767 : (short)-32768;
        }

        return samples;
    }

    private static uint GetPixel(WaveformRenderResult result, int x, int y)
    {
        var offset = ((y * result.Width) + x) * 4;
        return (uint)(result.Pixels[offset]
            | (result.Pixels[offset + 1] << 8)
            | (result.Pixels[offset + 2] << 16)
            | (result.Pixels[offset + 3] << 24));
    }
}
