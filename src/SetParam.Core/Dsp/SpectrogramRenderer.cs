using System.Runtime.InteropServices;
using SetParam.Core.Audio;

namespace SetParam.Core.Dsp;

/// <summary>
/// 频谱图渲染（Snack 风格：FFT / 窗长 / 窗函数 / 预加重 / 最高频率 / 亮度 / 对比度）。
/// 输出 BGRA；低能量黑、高能量白。
/// </summary>
public static class SpectrogramRenderer
{
    public static byte[] Render(
        WavData wav,
        double startSeconds,
        double lengthSeconds,
        int width,
        int height,
        SpectrogramOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(wav);
        if (width <= 0 || height <= 0)
        {
            return [];
        }

        options ??= new SpectrogramOptions();
        var fftSize = NormalizePowerOfTwo(options.FftLength, 256, 4096);
        var windowLength = Math.Clamp(options.WindowLength, 8, fftSize);
        var topFrequency = Math.Clamp(options.TopFrequency, 100, wav.SampleRate / 2.0);
        var preEmphasis = Math.Clamp(options.PreEmphasis, 0, 1);
        var window = BuildWindow(options.Window, windowLength);
        var pixels = new byte[width * height * 4];
        var buffer = MemoryMarshal.Cast<byte, uint>(pixels.AsSpan());
        buffer.Fill(0xFF000000);

        var startFrame = (int)(startSeconds * wav.SampleRate);
        var frames = Math.Max(1, (int)(lengthSeconds * wav.SampleRate));
        var hop = Math.Max(1, frames / width);
        var real = new float[fftSize];
        var imag = new float[fftSize];
        var maxBin = Math.Clamp((int)(topFrequency / wav.SampleRate * fftSize) + 1, 2, fftSize / 2);
        var magnitudes = new float[width * maxBin];
        var maxDb = -200f;

        for (var x = 0; x < width; x++)
        {
            Array.Clear(real);
            Array.Clear(imag);
            var center = startFrame + (x * hop);
            var begin = center - (windowLength / 2);
            var previous = 0f;
            for (var i = 0; i < windowLength; i++)
            {
                var index = begin + i;
                if ((uint)index >= (uint)wav.FrameCount)
                {
                    previous = 0;
                    continue;
                }

                var sample = 0f;
                for (var ch = 0; ch < wav.Channels; ch++)
                {
                    sample += wav.Samples[(index * wav.Channels) + ch];
                }

                sample /= wav.Channels;
                var emphasized = sample - (float)(preEmphasis * previous);
                previous = sample;
                real[i] = emphasized * window[i];
            }

            Fft.Transform(real, imag);

            for (var bin = 0; bin < maxBin; bin++)
            {
                var magnitude = MathF.Sqrt((real[bin] * real[bin]) + (imag[bin] * imag[bin])) / windowLength;
                var db = (float)(20 * Math.Log10(Math.Max(magnitude, 1e-9)));
                magnitudes[(x * maxBin) + bin] = db;
                if (db > maxDb)
                {
                    maxDb = db;
                }
            }
        }

        var floorDb = maxDb - 70;
        var contrast = Math.Clamp(options.Contrast, -100, 100) / 100.0;
        var brightness = Math.Clamp(options.Brightness, -100, 100) / 100.0;

        // 逐像素做频率插值，避免只有 93 个 bin 被拉高时出现横向黑缝。
        for (var x = 0; x < width; x++)
        {
            for (var y = 0; y < height; y++)
            {
                var fbin = (height - 1 - y) * (double)maxBin / Math.Max(height, 1);
                var b0 = Math.Clamp((int)fbin, 0, maxBin - 1);
                var b1 = Math.Clamp(b0 + 1, 0, maxBin - 1);
                var frac = fbin - b0;
                var db = (float)((magnitudes[(x * maxBin) + b0] * (1 - frac)) + (magnitudes[(x * maxBin) + b1] * frac));
                var normalized = Math.Clamp((db - floorDb) / 70.0, 0, 1);
                normalized = Math.Clamp(0.5 + ((normalized - 0.5) * (1 + contrast)) + brightness, 0, 1);
                var (r, g, b) = MapColor(normalized, options.Colormap);
                buffer[(y * width) + x] = (uint)(0xFF000000 | ((uint)r << 16) | ((uint)g << 8) | b);
            }
        }

        return pixels;
    }

    // 旧版 globalVar.tcl 的 sv(color1) / sv(color2) 调色板。
    private static readonly uint[] Color1 =
    [
        0x000000, 0x000044, 0x000066, 0x0000AA, 0x0000FF,
        0x0022FF, 0x0044FF, 0x0066FF, 0x0088FF, 0x00AAFF, 0x00CCFF, 0x00FFFF, 0x00FFEE,
        0x00FFCC, 0x00FFAA, 0x00FF88, 0x00FF66, 0x00FF44, 0x00FF22, 0x00FF00, 0x22FF00,
        0x44FF00, 0x66FF00, 0x88FF00, 0xAAFF00, 0xCCFF00, 0xFFEE00, 0xFFCC00, 0xFFAA00,
        0xFF8800, 0xFF6600, 0xFF4400, 0xFF2200, 0xFF0000,
    ];

    private static readonly uint[] Color2 =
    [
        0xFFFFFF, 0xBBBBFF, 0x7777FF, 0x3333FF, 0x0000FF, 0x0077FF, 0x00BBFF, 0x00FFFF,
        0x00FFBB, 0x00FF77, 0x00FF00, 0x33FF00, 0x77FF00, 0xBBFF00, 0xFFFF00, 0xFFBB00,
        0xFF7700, 0xFF3300, 0xFF0000,
    ];

    private static (byte R, byte G, byte B) MapColor(double value, string colormap)
    {
        value = Math.Clamp(value, 0, 1);
        if (string.Equals(colormap, "Color1", StringComparison.OrdinalIgnoreCase))
        {
            return SamplePalette(Color1, value);
        }

        if (string.Equals(colormap, "Color2", StringComparison.OrdinalIgnoreCase))
        {
            return SamplePalette(Color2, value);
        }

        var v = (byte)(value * 255);
        return (v, v, v);
    }

    private static (byte R, byte G, byte B) SamplePalette(uint[] palette, double value)
    {
        var position = value * (palette.Length - 1);
        var index = Math.Clamp((int)position, 0, palette.Length - 1);
        var next = Math.Min(index + 1, palette.Length - 1);
        var fraction = position - index;
        var a = palette[index];
        var b = palette[next];
        byte Lerp(int shift)
        {
            var av = (a >> shift) & 0xFF;
            var bv = (b >> shift) & 0xFF;
            return (byte)Math.Clamp((int)Math.Round(av + ((bv - av) * fraction)), 0, 255);
        }

        return (Lerp(16), Lerp(8), Lerp(0));
    }

    private static int NormalizePowerOfTwo(int value, int min, int max)
    {
        var result = min;
        while (result < value && result < max)
        {
            result <<= 1;
        }

        return Math.Clamp(result, min, max);
    }

    private static float[] BuildWindow(string kind, int length)
    {
        var window = new float[length];
        for (var i = 0; i < length; i++)
        {
            var phase = 2 * Math.PI * i / Math.Max(length - 1, 1);
            window[i] = kind switch
            {
                "Hanning" => (float)(0.5 * (1 - Math.Cos(phase))),
                "Blackman" => (float)(0.42 - (0.5 * Math.Cos(phase)) + (0.08 * Math.Cos(2 * phase))),
                "Bartlett" => (float)(1 - Math.Abs((2.0 * i / Math.Max(length - 1, 1)) - 1)),
                "Rectangle" => 1f,
                _ => (float)(0.54 - (0.46 * Math.Cos(phase))),
            };
        }

        return window;
    }
}
