/*
libpyin C# port — adapted for neworemo
===

Copyright (c) 2015-2017, Kanru Hua
All rights reserved.

Redistribution and use in source and binary forms, with or without modification,
are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this
list of conditions and the following disclaimer.

2. Redistributions in binary form must reproduce the above copyright notice,
this list of conditions and the following disclaimer in the documentation and/or
other materials provided with the distribution.

3. Neither the name of the copyright holder nor the names of its contributors
may be used to endorse or promote products derived from this software without
specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND
ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED
WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR
ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES
(INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES;
LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON
ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS
SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
*/

using System;

namespace SetParam.Core.Dsp
{
    using FP_TYPE = System.Double;

    public static class Common
    {
        public const FP_TYPE M_PI = 3.1415926535897932385;
        public const FP_TYPE EPS = 0.0000000001;

        public static FP_TYPE Max(FP_TYPE a, FP_TYPE b) => a > b ? a : b;
        public static FP_TYPE Min(FP_TYPE a, FP_TYPE b) => a < b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;

        /// <summary>
        /// Allocate a 2D array as array of rows.
        /// </summary>
        public static FP_TYPE[][] Malloc2D(int m, int n)
        {
            FP_TYPE[][] ret = new FP_TYPE[m][];
            for (int i = 0; i < m; i++)
                ret[i] = new FP_TYPE[n];
            return ret;
        }

        /// <summary>
        /// Fetch a frame of length nf centered at 'center' from signal x.
        /// Out-of-bounds samples are zero-padded.
        /// </summary>
        public static FP_TYPE[] FetchFrame(FP_TYPE[] x, int nx, int center, int nf)
        {
            FP_TYPE[] y = new FP_TYPE[nf];
            for (int i = 0; i < nf; i++)
            {
                int isrc = center + i - nf / 2;
                y[i] = (isrc >= 0 && isrc < nx) ? x[isrc] : 0;
            }
            return y;
        }
    }
}
