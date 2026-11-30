namespace Bassoon;

internal static partial class GlowAnalysis
{
    /// <summary>An in-place, iterative radix-2 FFT of one power-of-two size.</summary>
    private sealed class Fft
    {
        private readonly int _size;
        private readonly int[] _reverse;
        private readonly double[] _cos;
        private readonly double[] _sin;

        public Fft(int size)
        {
            _size = size;
            var bits = 0;
            while ((1 << bits) < size)
            {
                bits++;
            }

            _reverse = new int[size];
            for (var i = 0; i < size; i++)
            {
                var reversed = 0;
                for (int b = 0, v = i; b < bits; b++, v >>= 1)
                {
                    reversed = (reversed << 1) | (v & 1);
                }

                _reverse[i] = reversed;
            }

            _cos = new double[size / 2];
            _sin = new double[size / 2];
            for (var i = 0; i < size / 2; i++)
            {
                var angle = -2 * Math.PI * i / size;
                _cos[i] = Math.Cos(angle);
                _sin[i] = Math.Sin(angle);
            }
        }

        public void Transform(double[] re, double[] im)
        {
            for (var i = 0; i < _size; i++)
            {
                var j = _reverse[i];
                if (j > i)
                {
                    (re[i], re[j]) = (re[j], re[i]);
                    (im[i], im[j]) = (im[j], im[i]);
                }
            }

            for (var length = 2; length <= _size; length <<= 1)
            {
                var half = length >> 1;
                var stride = _size / length;
                for (var start = 0; start < _size; start += length)
                {
                    for (var k = 0; k < half; k++)
                    {
                        var wr = _cos[k * stride];
                        var wi = _sin[k * stride];
                        var a = start + k;
                        var b = a + half;
                        var tr = (re[b] * wr) - (im[b] * wi);
                        var ti = (re[b] * wi) + (im[b] * wr);
                        re[b] = re[a] - tr;
                        im[b] = im[a] - ti;
                        re[a] += tr;
                        im[a] += ti;
                    }
                }
            }
        }
    }
}
