/*
libpyin C# port — adapted for neworemo
=== 
Copyright (c) 2015-2017, Kanru Hua. All rights reserved.
(see Common.cs for full license)
*/

namespace SetParam.Core.Dsp
{
    using FP_TYPE = System.Double;

    /// <summary>
    /// pYIN configuration parameters.
    /// </summary>
    public struct PyinConfig
    {
        public FP_TYPE fmin;     // minimum frequency (Hz)
        public FP_TYPE fmax;     // maximum frequency (Hz)
        public int nq;           // quantization (semitone bins)
        public int w;            // YIN correlation window length
        public FP_TYPE beta_a;   // alpha param. for prior distribution of threshold
        public FP_TYPE beta_u;   // mean param. for prior distribution of threshold
        public FP_TYPE threshold;// increase the probability of a candidate if d'(tau) < threshold
        public FP_TYPE bias;     // voicing bias: > 1: towards voiced, < 1: towards unvoiced
        public FP_TYPE ptrans;   // voicing/unvoicing transition probability
        public int trange;       // maximum allowed transition distance (semitones)
        public int nf;           // size of analysis frame (samples)
        public int nhop;         // hop size between consecutive frames (samples)

        /// <summary>Initialize pYIN config with default values for a given hop size.</summary>
        public static PyinConfig Init(int nhop)
        {
            PyinConfig ret = new PyinConfig();
            ret.fmin = 50.0;
            ret.fmax = 800.0;
            ret.nq = 480;
            ret.w = 300;
            ret.beta_a = 1.7;
            ret.beta_u = 0.2;
            ret.threshold = 0.02;
            ret.bias = 1.0;
            ret.ptrans = 0.003;
            ret.trange = 12;
            ret.nf = 1024;
            ret.nhop = nhop;
            return ret;
        }

        /// <summary>Compute transition range from quantization and frequency range.</summary>
        public static int Trange(int nq, FP_TYPE fmin, FP_TYPE fmax)
        {
            SemitoneWrapper smtdesc = MathFuncs.WrapperFromFrange(fmin, fmax);
            return (int)(nq / smtdesc.a * 0.25); // ±0.25 octave
        }
    }
}
