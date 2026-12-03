namespace SetParam.Core.Dsp;

/// <summary>最小的就地 radix-2 FFT（长度必须是 2 的幂）。</summary>
public static class Fft
{
    public static void Transform(float[] real, float[] imag)
    {
        var n = real.Length;
        if (n == 0 || (n & (n - 1)) != 0 || imag.Length != n)
        {
            throw new ArgumentException("FFT 长度必须是 2 的幂且实虚部等长。");
        }

        var j = 0;
        for (var i = 1; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1)
            {
                j ^= bit;
            }

            j ^= bit;
            if (i < j)
            {
                (real[i], real[j]) = (real[j], real[i]);
                (imag[i], imag[j]) = (imag[j], imag[i]);
            }
        }

        for (var len = 2; len <= n; len <<= 1)
        {
            var angle = -2.0 * Math.PI / len;
            var wReal = Math.Cos(angle);
            var wImag = Math.Sin(angle);
            for (var i = 0; i < n; i += len)
            {
                double curReal = 1;
                double curImag = 0;
                for (var k = 0; k < len / 2; k++)
                {
                    var uReal = real[i + k];
                    var uImag = imag[i + k];
                    var vReal = (float)((real[i + k + (len / 2)] * curReal) - (imag[i + k + (len / 2)] * curImag));
                    var vImag = (float)((real[i + k + (len / 2)] * curImag) + (imag[i + k + (len / 2)] * curReal));
                    real[i + k] = (float)(uReal + vReal);
                    imag[i + k] = (float)(uImag + vImag);
                    real[i + k + (len / 2)] = (float)(uReal - vReal);
                    imag[i + k + (len / 2)] = (float)(uImag - vImag);

                    var nextReal = (curReal * wReal) - (curImag * wImag);
                    curImag = (curReal * wImag) + (curImag * wReal);
                    curReal = nextReal;
                }
            }
        }
    }
}
