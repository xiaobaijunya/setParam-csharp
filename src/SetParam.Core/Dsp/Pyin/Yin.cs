/*
libpyin C# port — adapted for neworemo
=== 
Copyright (c) 2015-2017, Kanru Hua. All rights reserved.
(see Common.cs for full license)
*/

using System;

namespace SetParam.Core.Dsp
{
    using FP_TYPE = System.Double;

    /// <summary>
    /// YIN fundamental frequency estimation algorithm.
    /// </summary>
    public static class Yin
    {
        /// <summary>
        /// Compute sum of squared differences between x[0..w-1] and x[t..t+w-1].
        /// </summary>
        private static FP_TYPE DiffSum(FP_TYPE[] x, int t, int w)
        {
            FP_TYPE ret = 0;
            for (int i = 0; i < w; i++)
            {
                FP_TYPE d = x[i] - x[t + i];
                ret += d * d;
            }
            return ret;
        }

        /// <summary>
        /// Compute YIN cumulative mean normalized difference function.
        /// Returns array of length (nx - w).
        /// </summary>
        public static FP_TYPE[] YinCorr(FP_TYPE[] x, int nx, int w)
        {
            int nd = nx - w;
            FP_TYPE[] d = new FP_TYPE[nd];

            d[0] = 1.0;
            FP_TYPE normFactor = 0;
            for (int i = 1; i < nd; i++)
            {
                FP_TYPE diff = DiffSum(x, i, w);
                normFactor += diff;
                d[i] = diff * i / (normFactor <= Common.EPS ? Common.EPS : normFactor);
            }

            return d;
        }

        /// <summary>
        /// Quadratic interpolation around index k in array x.
        /// Returns the interpolated value; stores interpolated peak position in y.
        /// </summary>
        public static FP_TYPE QInterp(FP_TYPE[] x, int k, out FP_TYPE y)
        {
            FP_TYPE a = x[k - 1];
            FP_TYPE b = x[k];
            FP_TYPE c = x[k + 1];
            FP_TYPE a1 = (a + c) / 2.0 - b;
            FP_TYPE a2 = c - b - a1;
            FP_TYPE x1 = -a2 / a1 * 0.5;

            x1 = (Math.Abs(x1) < 1.0) ? x1 : 0; // clamp to valid range

            y = k + x1;
            return a1 * x1 * x1 + a2 * x1 + b;
        }
    }
}
