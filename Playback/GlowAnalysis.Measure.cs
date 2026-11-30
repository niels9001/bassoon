namespace Bassoon;

internal static partial class GlowAnalysis
{
    private const int Block = BassoonMetrics.GlowBlockSamples;
    private const int FftSize = BassoonMetrics.GlowFftSize;
    private const int Hop = BassoonMetrics.GlowFftHop;
    private const int FramesPerBlock = Block / Hop;

    // Frame i of block k is centred on the middle of hop i: 4096k + 256 + 512i. The window
    // starts half an FFT before that, so the buffer starts 768 samples before the block.
    private const int Lead = (FftSize / 2) - (Hop / 2);
    private const int Window = Block + FftSize - Hop;
    private const int Keep = Window - Block;
    private const int BufferSamples = Window - Lead;

    /// <summary>
    /// Measures each block of 4096 samples: eight Hann-windowed FFT frames, the power in seven
    /// octave bands, averaged over the frames, then turned into bar heights.
    /// </summary>
    private static GlowLevels Measure(Stream stream, CancellationToken cancel)
    {
        var format = ReadHeader(stream);
        var reader = new PcmReader(stream, format);
        var bands = Bands(format.Rate);
        var fft = new Fft(FftSize);
        var hann = new double[FftSize];
        for (var n = 0; n < FftSize; n++)
        {
            hann[n] = 0.5 - (0.5 * Math.Cos(2 * Math.PI * n / FftSize));
        }

        var re = new double[FftSize];
        var im = new double[FftSize];
        var power = new double[BassoonMetrics.GlowBars];
        var buffer = new float[Window];
        var heights = new List<float>(1 << 14);
        long total = Fill(reader, buffer.AsSpan(Lead));
        for (long k = 0; total > Block * k; k++)
        {
            if ((k & 31) == 0)
            {
                cancel.ThrowIfCancellationRequested();
            }

            Array.Clear(power);
            for (var pair = 0; pair < FramesPerBlock; pair += 2)
            {
                // Two real frames share one complex FFT: a in the real part, b in the imaginary.
                var a = pair * Hop;
                var b = a + Hop;
                for (var n = 0; n < FftSize; n++)
                {
                    re[n] = buffer[a + n] * hann[n];
                    im[n] = buffer[b + n] * hann[n];
                }

                fft.Transform(re, im);
                for (var j = 0; j < bands.Length; j++)
                {
                    for (var bin = bands[j].First; bin <= bands[j].Last; bin++)
                    {
                        double zr = re[bin], zi = im[bin], mr = re[FftSize - bin], mi = im[FftSize - bin];
                        power[j] += ((((zr + mr) * (zr + mr)) + ((zi - mi) * (zi - mi)))
                            + (((zi + mi) * (zi + mi)) + ((zr - mr) * (zr - mr)))) / 4;
                    }
                }
            }

            for (var j = 0; j < power.Length; j++)
            {
                heights.Add((float)BarHeight(power[j] / FramesPerBlock, j));
            }

            Array.Copy(buffer, Block, buffer, 0, Keep);
            total += Fill(reader, buffer.AsSpan(Keep));
        }

        return new GlowLevels((double)Block / format.Rate, [.. heights]);
    }

    /// <summary>A band's mean power in dB against a full-scale sine, scaled and floored.</summary>
    private static double BarHeight(double power, int bar)
    {
        if (power <= 0)
        {
            return BassoonMetrics.GlowFloorHeight;
        }

        var level = 10 * Math.Log10(power / BassoonMetrics.GlowReferencePower);
        return Math.Max(BassoonMetrics.GlowFloorHeight, BassoonMetrics.GlowGain * (level - BassoonMetrics.GlowThresholds[bar]));
    }

    /// <summary>The FFT bins of each octave band: from f/√2 to f·√2 around 190·1.22^j Hz.</summary>
    private static (int First, int Last)[] Bands(int rate)
    {
        var bands = new (int First, int Last)[BassoonMetrics.GlowBars];
        for (var j = 0; j < bands.Length; j++)
        {
            var centre = BassoonMetrics.GlowBandBase * Math.Pow(BassoonMetrics.GlowBandRatio, j);
            var low = centre / Math.Sqrt(2);
            var high = centre * Math.Sqrt(2);
            int first = int.MaxValue, last = int.MinValue;
            for (var bin = 1; bin < FftSize / 2; bin++)
            {
                var f = bin * (double)rate / FftSize;
                if (f >= low && f <= high)
                {
                    first = Math.Min(first, bin);
                    last = Math.Max(last, bin);
                }
            }

            bands[j] = first <= last ? (first, last) : (1, 0);
        }

        return bands;
    }

    private static int Fill(PcmReader reader, Span<float> target)
    {
        var filled = 0;
        while (filled < target.Length && reader.Read(target[filled..]) is var read and > 0)
        {
            filled += read;
        }

        target[filled..].Clear();
        return filled;
    }
}
