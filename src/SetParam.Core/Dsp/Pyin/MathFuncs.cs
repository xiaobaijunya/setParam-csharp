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

    public struct SemitoneWrapper
    {
        public FP_TYPE a;
        public FP_TYPE b;
        public FP_TYPE fmax;
        public FP_TYPE fmin;
        public FP_TYPE fconst;
        public int nq;
    }

    public static class MathFuncs
    {
        private const FP_TYPE FCONST = 127.09;
        private const int NQDEFAULT = 480;

        /// <summary>Sum of all elements in src.</summary>
        public static FP_TYPE Sum(FP_TYPE[] src, int n)
        {
            FP_TYPE ret = 0;
            for (int i = 0; i < n; i++)
                ret += src[i];
            return ret;
        }

        /// <summary>Maximum element in src.</summary>
        public static FP_TYPE MaxValue(FP_TYPE[] src, int n)
        {
            FP_TYPE ret = src[0];
            for (int i = 1; i < n; i++)
                if (src[i] > ret) ret = src[i];
            return ret;
        }

        /// <summary>Minimum element in src.</summary>
        public static FP_TYPE MinValue(FP_TYPE[] src, int n)
        {
            FP_TYPE ret = src[0];
            for (int i = 1; i < n; i++)
                if (src[i] < ret) ret = src[i];
            return ret;
        }

        /// <summary>Generate a Hanning window of length n.</summary>
        public static FP_TYPE[] Hanning(int n)
        {
            FP_TYPE[] ret = new FP_TYPE[n];
            for (int i = 0; i < n; i++)
                ret[i] = 0.5 * (1.0 - Math.Cos(2.0 * Common.M_PI * i / (n - 1)));
            return ret;
        }

        /// <summary>Generate a Hamming window of length n.</summary>
        public static FP_TYPE[] Hamming(int n)
        {
            FP_TYPE[] ret = new FP_TYPE[n];
            for (int i = 0; i < n; i++)
                ret[i] = 0.54 - 0.46 * Math.Cos(2.0 * Common.M_PI * i / (n - 1));
            return ret;
        }

        /// <summary>Generate a Blackman-Harris window of length n.</summary>
        public static FP_TYPE[] BlackmanHarris(int n)
        {
            FP_TYPE[] ret = new FP_TYPE[n];
            const FP_TYPE a0 = 0.35875;
            const FP_TYPE a1 = 0.48829;
            const FP_TYPE a2 = 0.14128;
            const FP_TYPE a3 = 0.01168;
            for (int i = 0; i < n; i++)
                ret[i] = a0 - a1 * Math.Cos(2.0 * Common.M_PI * i / n)
                           + a2 * Math.Cos(4.0 * Common.M_PI * i / n)
                           - a3 * Math.Cos(6.0 * Common.M_PI * i / n);
            return ret;
        }

        /// <summary>
        /// Compute normalized beta PDF values over [from, to] with 'number' points.
        /// </summary>
        public static FP_TYPE[] NormalizedBetaPdf(FP_TYPE a, FP_TYPE b, FP_TYPE from, FP_TYPE to, int number)
        {
            FP_TYPE[] ret = new FP_TYPE[number];
            FP_TYPE gallop = (to - from) / number;
            for (int i = 0; i < number; i++)
            {
                FP_TYPE x = from + gallop * i;
                ret[i] = Math.Pow(x, a - 1) * Math.Pow(1 - x, b - 1);
            }
            // enforce monotonicity (from right to left)
            for (int i = number - 2; i > 0; i--)
                if (ret[i] < ret[i + 1]) ret[i] = ret[i + 1];
            FP_TYPE normFactor = 1.0 / Sum(ret, number);
            for (int i = 0; i < number; i++)
                ret[i] *= normFactor;
            return ret;
        }

        /// <summary>Compute beta parameter b from a and mean u.</summary>
        public static FP_TYPE BetaBFromAU(FP_TYPE a, FP_TYPE u)
        {
            return (a - a * u) / u;
        }

        /// <summary>Create semitone wrapper from frequency range.</summary>
        public static SemitoneWrapper WrapperFromFrange(FP_TYPE fmin, FP_TYPE fmax)
        {
            SemitoneWrapper ret;
            FP_TYPE k1 = Math.Log2(fmax / FCONST);
            FP_TYPE k2 = Math.Log2(fmin / FCONST);
            ret.a = k1 - k2;
            ret.b = k2 / (k2 - k1);
            ret.fmax = fmax;
            ret.fmin = fmin;
            ret.nq = NQDEFAULT;
            ret.fconst = FCONST;
            return ret;
        }

        /// <summary>Convert frequency to semitone bin index.</summary>
        public static int SemitoneFromFreq(SemitoneWrapper wrapper, FP_TYPE freq)
        {
            FP_TYPE semitoneFp = Math.Log2(freq / wrapper.fconst) * wrapper.nq / wrapper.a + wrapper.b * wrapper.nq;
            return (int)Math.Floor(semitoneFp);
        }

        /// <summary>Convert semitone bin index back to frequency.</summary>
        public static FP_TYPE FreqFromSemitone(SemitoneWrapper wrapper, int semitone)
        {
            FP_TYPE semitoneFp = semitone;
            return Math.Pow(2, (semitoneFp - wrapper.b * wrapper.nq) * wrapper.a / wrapper.nq) * wrapper.fconst;
        }
    }
}
