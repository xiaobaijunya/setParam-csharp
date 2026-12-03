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
    /// pYIN (Probabilistic YIN) — monophonic pitch estimation with voicing detection.
    /// Implements the full YIN + Viterbi decoding pipeline.
    /// </summary>
    public static class Pyin
    {
        /// <summary>
        /// Find valleys (local minima) in array x within [begin, end).
        /// Each found valley lowers the threshold by step.
        /// </summary>
        private static int[] FindValleys(FP_TYPE[] x, int nx, FP_TYPE threshold, FP_TYPE step,
            int begin, int end, out int nv)
        {
            int[] ret = new int[nx];
            nv = 0;
            int limit = Common.Min(nx - 1, end);
            for (int i = begin; i < limit; i++)
            {
                if (x[i - 1] > x[i] && x[i + 1] > x[i] && x[i] < threshold)
                {
                    threshold = x[i] - step;
                    ret[nv++] = i;
                }
            }
            return ret;
        }

        /// <summary>
        /// Transition probability for staying in same type (exposed→exposed or hidden→hidden).
        /// </summary>
        private static FP_TYPE PTransitionSame(PyinConfig param, int ds)
        {
            return (1.0 - param.ptrans) * (1.0 - (FP_TYPE)ds / (param.trange + 1)) *
                (param.trange + 1);
        }

        /// <summary>
        /// Transition probability for switching type (hidden→exposed or exposed→hidden).
        /// </summary>
        private static FP_TYPE PTransitionDiff(PyinConfig param, int ds)
        {
            return param.ptrans * (1.0 - (FP_TYPE)ds / (param.trange + 1)) *
                (param.trange + 1);
        }

        /// <summary>
        /// Pick the candidate frequency closest to x from the list.
        /// </summary>
        private static FP_TYPE PickNearestCandidate(FP_TYPE[] list, int n, FP_TYPE x)
        {
            if (n == 0) return x;
            FP_TYPE dist = Math.Abs(list[0] - x);
            int idx = 0;
            for (int i = 1; i < n; i++)
            {
                if (Math.Abs(list[i] - x) < dist)
                {
                    dist = Math.Abs(list[i] - x);
                    idx = i;
                }
            }
            return list[idx];
        }

        /// <summary>
        /// Viterbi decoder with HIDDEN (unvoiced) states.
        /// Searches for the most likely path through:
        /// - Exposed states: the F0 candidates at each frame (sparse)
        /// - Hidden states: one per semitone bin (dense, representing unvoiced)
        /// </summary>
        private static void ViterbiDecode(
            int[] pint,
            PyinConfig param,
            int nstate,
            FP_TYPE[][] obsrvProbs,
            int[][] obsrvStates,
            int[] obsrvCounts,
            int T,
            int nhiddenprune)
        {
            // Precompute log transition probabilities (time-independent)
            FP_TYPE[] logTransSame = new FP_TYPE[nstate];
            FP_TYPE[] logTransDiff = new FP_TYPE[nstate];
            for (int d = 0; d < nstate; d++)
            {
                logTransSame[d] = Math.Log(Math.Max(PTransitionSame(param, d), Common.EPS));
                logTransDiff[d] = Math.Log(Math.Max(PTransitionDiff(param, d), Common.EPS));
            }

            int trange = param.trange;
            int ntransh = Common.Min(trange, nhiddenprune);

            // Exposed layer: one entry per candidate per frame
            FP_TYPE[][] a_exp = new FP_TYPE[T][];
            int[][] p_exp = new int[T][];
            for (int t = 0; t < T; t++)
            {
                a_exp[t] = new FP_TYPE[obsrvCounts[t]];
                p_exp[t] = new int[obsrvCounts[t]];
            }

            // Hidden layer: one entry per state per frame (flattened)
            FP_TYPE[] a_hid = new FP_TYPE[T * nstate];
            int[] p_hid = new int[T * nstate];

            // ---- Initialization (frame 0) ----
            FP_TYPE pexposed = 0;
            for (int n = 0; n < obsrvCounts[0]; n++)
            {
                FP_TYPE P = obsrvProbs[0][n];
                a_exp[0][n] = Math.Log(Math.Max(P, Common.EPS));
                pexposed += P;
            }
            FP_TYPE phidden = Math.Log(Math.Max(1.0 - pexposed, 0.00001));
            for (int i = 0; i < nstate; i++)
                a_hid[0 * nstate + i] = phidden;

            // ---- DP recursion ----
            for (int t = 1; t < T; t++)
            {
                int ncount = obsrvCounts[t];
                int ncountPrev = obsrvCounts[t - 1];

                // --- Exposed layer ---
                pexposed = 0;
                for (int n = 0; n < ncount; n++)
                {
                    int i = obsrvStates[t][n];
                    FP_TYPE maxp = -3e10;
                    int maxj = 0;

                    // hidden(t-1) → exposed(t)
                    int jStart = Common.Max(0, i - trange);
                    int jEnd = Common.Min(nstate, i + trange + 1);
                    for (int j = jStart; j < jEnd; j++)
                    {
                        int ds = Math.Abs(i - j);
                        FP_TYPE psum = a_hid[(t - 1) * nstate + j] + logTransDiff[ds];
                        if (psum > maxp) { maxp = psum; maxj = -j - 1; }
                    }

                    // exposed(t-1) → exposed(t)
                    for (int nprv = 0; nprv < ncountPrev; nprv++)
                    {
                        int j = obsrvStates[t - 1][nprv];
                        int ds = Math.Abs(i - j);
                        if (ds > trange) continue;
                        FP_TYPE psum = a_exp[t - 1][nprv] + logTransSame[ds];
                        if (psum > maxp) { maxp = psum; maxj = nprv; }
                    }

                    pexposed += obsrvProbs[t][n];
                    a_exp[t][n] = maxp + Math.Log(Math.Max(obsrvProbs[t][n], Common.EPS));
                    p_exp[t][n] = maxj;
                }

                // --- Hidden layer ---
                phidden = Math.Log(Math.Max(1.0 - pexposed, 0.00001));
                for (int i = 0; i < nstate; i++)
                {
                    FP_TYPE maxp = -3e10;
                    int maxj = 0;

                    // hidden(t-1) → hidden(t)
                    int jStart = Common.Max(0, i - ntransh);
                    int jEnd = Common.Min(nstate, i + ntransh + 1);
                    for (int j = jStart; j < jEnd; j++)
                    {
                        int ds = Math.Abs(i - j);
                        FP_TYPE psum = a_hid[(t - 1) * nstate + j] + logTransSame[ds];
                        if (psum > maxp) { maxp = psum; maxj = -j - 1; }
                    }

                    // exposed(t-1) → hidden(t)
                    for (int nprv = 0; nprv < ncountPrev; nprv++)
                    {
                        int j = obsrvStates[t - 1][nprv];
                        int ds = Math.Abs(i - j);
                        if (ds > trange) continue;
                        FP_TYPE psum = a_exp[t - 1][nprv] + logTransDiff[ds];
                        if (psum > maxp) { maxp = psum; maxj = nprv; }
                    }

                    a_hid[t * nstate + i] = maxp + phidden;
                    p_hid[t * nstate + i] = maxj;
                }
            }

            // ---- Termination ----
            FP_TYPE optim = -3e10;
            int maxi = 0;
            int tLast = T - 1;

            for (int i = 0; i < nstate; i++)
            {
                if (a_hid[tLast * nstate + i] > optim)
                {
                    optim = a_hid[tLast * nstate + i];
                    maxi = -i - 1;
                }
            }
            for (int i = 0; i < obsrvCounts[tLast]; i++)
            {
                if (a_exp[tLast][i] > optim)
                {
                    optim = a_exp[tLast][i];
                    maxi = i;
                }
            }

            // ---- Backtracking ----
            pint[tLast] = maxi;
            for (int t = tLast; t > 0; t--)
            {
                int prev = pint[t];
                if (prev < 0)
                    pint[t - 1] = p_hid[t * nstate + (-prev - 1)];
                else
                    pint[t - 1] = p_exp[t][prev];
            }

            // ---- Convert to state indices ----
            for (int t = 0; t < T; t++)
            {
                if (pint[t] < 0)
                    pint[t] = nstate - pint[t] - 1;
                else
                    pint[t] = obsrvStates[t][pint[t]];
            }
        }

        /// <summary>
        /// Main pYIN analysis function.
        /// Returns an array of F0 values (0 = unvoiced).
        /// </summary>
        public static FP_TYPE[] Analyze(PyinConfig param, FP_TYPE[] x, int nx, FP_TYPE fs, out int nfrm)
        {
            int nf = param.nf;
            int yinW = param.w;
            int nhop = param.nhop;
            nfrm = nx / nhop;
            FP_TYPE[] ret = new FP_TYPE[nfrm];
            int[] pint = new int[nfrm];
            int nd = nf - yinW;

            SemitoneWrapper smtdesc = MathFuncs.WrapperFromFrange(param.fmin, param.fmax);
            smtdesc.nq = param.nq;

            // Beta prior for threshold distribution
            FP_TYPE[] betapdf = MathFuncs.NormalizedBetaPdf(param.beta_a,
                MathFuncs.BetaBFromAU(param.beta_a, param.beta_u), 0, 1, 100);

            // Prepare observation data for Viterbi
            FP_TYPE[][] obsrvProbs = new FP_TYPE[nfrm][];
            int[][] obsrvStates = new int[nfrm][];
            int[] obsrvCounts = new int[nfrm];
            FP_TYPE[][] candf = new FP_TYPE[nfrm][];

            for (int i = 0; i < nfrm; i++)
            {
                // Fetch and de-mean the frame
                FP_TYPE[] xfrm = Common.FetchFrame(x, nx, i * nhop, nf);
                FP_TYPE xmean = MathFuncs.Sum(xfrm, nf) / nf;
                for (int j = 0; j < nf; j++)
                    xfrm[j] -= xmean;

                // YIN correlation
                FP_TYPE[] d = Yin.YinCorr(xfrm, nf, yinW);

                // Find valleys
                int nv;
                int[] vi = FindValleys(d, nd, 1.0, 0.01,
                    (int)(fs / param.fmax), (int)(fs / param.fmin), out nv);

                obsrvProbs[i] = new FP_TYPE[nv];
                obsrvStates[i] = new int[nv];
                obsrvCounts[i] = nv;
                candf[i] = new FP_TYPE[nv];

                FP_TYPE ptotal = 0;
                for (int j = 0; j < nv; j++)
                {
                    int period = vi[j];
                    FP_TYPE pinterp = period;
                    Yin.QInterp(d, period, out pinterp);
                    FP_TYPE freq = fs / pinterp;
                    candf[i][j] = freq;

                    int bin = MathFuncs.SemitoneFromFreq(smtdesc, freq);

                    // Compute observation probability using beta prior
                    FP_TYPE p = 0;
                    FP_TYPE v0 = j == 0 ? 1.0 : (d[vi[j - 1]] + Common.EPS);
                    FP_TYPE v1 = j == nv - 1 ? 0.0 : (d[vi[j + 1]] + Common.EPS);
                    int kStart = (int)Math.Floor(v1 * 100);
                    int kEnd = (int)Math.Floor(v0 * 100);
                    for (int k = kStart; k < kEnd; k++)
                    {
                        if (k >= 0 && k < 100)
                            p += betapdf[k] * (d[vi[j]] < (FP_TYPE)k / 100.0 ? 1.0 : 0.01);
                    }
                    p = p > 0.99 ? 0.99 : p;
                    p *= param.bias;

                    if (freq > param.fmax || freq < param.fmin)
                        p = Common.EPS;

                    obsrvStates[i][j] = bin;
                    obsrvProbs[i][j] = p;
                    ptotal += p;
                }

                // Threshold emphasis heuristic
                FP_TYPE ptotalNew = 0;
                const FP_TYPE emphasis = 5.0;
                for (int j = 0; j < nv; j++)
                {
                    if (d[vi[j]] < param.threshold)
                        obsrvProbs[i][j] *= emphasis;
                    ptotalNew += obsrvProbs[i][j];
                }
                for (int j = 0; j < nv; j++)
                    obsrvProbs[i][j] *= ptotal / ptotalNew;
            }

            // Viterbi decoding
            ViterbiDecode(pint, param, smtdesc.nq, obsrvProbs, obsrvStates, obsrvCounts, nfrm, 4);

            // Convert state indices to F0
            for (int i = 0; i < nfrm; i++)
            {
                if (pint[i] >= smtdesc.nq)
                    ret[i] = 0; // unvoiced
                else
                {
                    ret[i] = PickNearestCandidate(candf[i], obsrvCounts[i],
                        MathFuncs.FreqFromSemitone(smtdesc, pint[i]));
                }
            }

            // Boundary compensation: extend voicing region backward
            int frameOffset = nf / nhop;
            for (int i = 1; i < nfrm; i++)
            {
                if (pint[i] < smtdesc.nq && pint[i - 1] >= smtdesc.nq)
                {
                    for (int j = 1; j <= frameOffset && i - j >= 0; j++)
                        ret[i - j] = ret[i];
                }
            }

            return ret;
        }

        /// <summary>
        /// Convenience overload: Analyze without requiring the out parameter.
        /// </summary>
        public static FP_TYPE[] Analyze(PyinConfig param, FP_TYPE[] x, int nx, FP_TYPE fs)
        {
            return Analyze(param, x, nx, fs, out _);
        }
    }
}
