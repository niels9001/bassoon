using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Bassoon;

internal static partial class GlowAnalysis
{
    private readonly record struct WavFormat(int Channels, int Rate, long? DataLength);

    /// <summary>
    /// Reads a RIFF/WAVE header up to the start of its sample data. Accepts 16-bit PCM with one
    /// or two channels, the only output the decode step asks for.
    /// </summary>
    private static WavFormat ReadHeader(Stream stream)
    {
        Span<byte> riff = stackalloc byte[12];
        stream.ReadExactly(riff);
        if (!riff[..4].SequenceEqual("RIFF"u8) || !riff[8..].SequenceEqual("WAVE"u8))
        {
            throw new InvalidDataException("The decoded audio isn't a WAVE file.");
        }

        Span<byte> chunk = stackalloc byte[8];
        Span<byte> format = stackalloc byte[16];
        var channels = 0;
        var rate = 0;
        while (true)
        {
            stream.ReadExactly(chunk);
            long size = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
            var pad = size & 1;
            if (chunk[..4].SequenceEqual("fmt "u8))
            {
                if (size < format.Length)
                {
                    throw new InvalidDataException("The WAVE format chunk is too short.");
                }

                stream.ReadExactly(format);
                var tag = BinaryPrimitives.ReadUInt16LittleEndian(format);
                channels = BinaryPrimitives.ReadUInt16LittleEndian(format[2..]);
                rate = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(format[4..]), int.MaxValue);
                var bits = BinaryPrimitives.ReadUInt16LittleEndian(format[14..]);
                if (tag is not (1 or 0xFFFE) || channels is < 1 or > 2 || rate <= 0 || bits != 16)
                {
                    throw new InvalidDataException("The decoded audio isn't 16-bit PCM.");
                }

                stream.Seek(size - format.Length + pad, SeekOrigin.Current);
            }
            else if (chunk[..4].SequenceEqual("data"u8))
            {
                if (channels == 0)
                {
                    throw new InvalidDataException("The WAVE data comes before its format.");
                }

                // A writer that never went back to fill in the size leaves 0 or ~0; read to the end.
                var unknown = size == 0 || size == uint.MaxValue || size > stream.Length - stream.Position;
                return new WavFormat(channels, rate, unknown ? null : size);
            }
            else
            {
                stream.Seek(size + pad, SeekOrigin.Current);
            }
        }
    }

    /// <summary>Reads 16-bit PCM and mixes it to mono floats: (L + R) / 2, full scale 1.</summary>
    private sealed class PcmReader
    {
        /// <summary>The most samples one call reads.</summary>
        public const int MaxRead = BufferSamples;

        private readonly Stream _stream;
        private readonly int _channels;
        private readonly int _frameBytes;
        private readonly byte[] _bytes;
        private long _remaining;

        public PcmReader(Stream stream, WavFormat format)
        {
            _stream = stream;
            _channels = format.Channels;
            _frameBytes = format.Channels * sizeof(short);
            _bytes = new byte[MaxRead * _frameBytes];
            _remaining = format.DataLength ?? long.MaxValue;
        }

        /// <summary>Fills as much of <paramref name="target"/> as the file allows and returns the count.</summary>
        public int Read(Span<float> target)
        {
            var want = (int)Math.Min(Math.Min(target.Length, MaxRead) * (long)_frameBytes, _remaining);
            want -= want % _frameBytes;
            if (want <= 0)
            {
                return 0;
            }

            var got = _stream.ReadAtLeast(_bytes.AsSpan(0, want), want, throwOnEndOfStream: false);
            got -= got % _frameBytes;
            _remaining -= got;
            var samples = MemoryMarshal.Cast<byte, short>(_bytes.AsSpan(0, got));
            var frames = got / _frameBytes;
            if (_channels == 2)
            {
                for (var i = 0; i < frames; i++)
                {
                    target[i] = (samples[2 * i] + samples[(2 * i) + 1]) / 65536f;
                }
            }
            else
            {
                for (var i = 0; i < frames; i++)
                {
                    target[i] = samples[i] / 32768f;
                }
            }

            return frames;
        }
    }
}
