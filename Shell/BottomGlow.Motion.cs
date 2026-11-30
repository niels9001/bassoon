using System.Diagnostics;

namespace Bassoon;

internal sealed partial class BottomGlow
{
    /// <summary>
    /// Where the seven bars are and where they are heading. While a song plays, each bar glides
    /// in a straight line from one block's level to the next. A pause or stop sinks them to
    /// silence; a song that is still opening holds them where they are.
    /// </summary>
    private sealed class GlowMotion
    {
        // The bars' heights when the state last changed.
        private readonly double[] _from = Floor();

        private Mode _mode = Mode.Decay;
        private PlaybackSnapshot _snap = PlaybackSnapshot.None;
        private GlowLevels? _levels;

        // The song's position, in seconds, and the Stopwatch time when the state last changed.
        private double _anchor;
        private long _stamp;

        private enum Mode
        {
            Decay,
            Hold,
            Pinned,
            Follow,
        }

        /// <summary>
        /// Takes the bars from wherever they are at <paramref name="now"/> toward the new state,
        /// or holds them there while <paramref name="still"/>.
        /// </summary>
        public void Retarget(PlaybackSnapshot snap, GlowLevels? levels, long now, bool still)
        {
            Evaluate(now, _from);
            _snap = snap;
            _levels = levels;
            _stamp = now;
            _anchor = snap.PositionAt(now).TotalSeconds;
            _mode = still ? Mode.Hold
                : snap.Track is null ? Mode.Decay
                : snap.State == PlaybackState.Loading ? Mode.Hold
                : snap.State != PlaybackState.Playing || levels is null ? Mode.Decay
                : snap.Pinned ? Mode.Pinned
                : Mode.Follow;
        }

        /// <summary>Writes the bar heights at <paramref name="now"/>, in DIP above the window's bottom edge.</summary>
        public void Evaluate(long now, double[] heights)
        {
            switch (_mode)
            {
                case Mode.Hold:
                    if (!ReferenceEquals(heights, _from))
                    {
                        _from.CopyTo(heights, 0);
                    }

                    break;
                case Mode.Pinned:
                    Steady(_anchor, heights);
                    break;
                case Mode.Follow:
                    Follow(_snap.PositionAt(now).TotalSeconds, heights);
                    break;
                default:
                    var k = Math.Min(1, Stopwatch.GetElapsedTime(_stamp, now) / BassoonMotion.GlowDecay);
                    for (var j = 0; j < heights.Length; j++)
                    {
                        heights[j] = Lerp(_from[j], BassoonMetrics.GlowFloorHeight, k);
                    }

                    break;
            }
        }

        /// <summary>Whether the bars will look different on the next frame.</summary>
        public bool IsMoving(long now) => _mode switch
        {
            Mode.Follow => true,
            Mode.Decay => Stopwatch.GetElapsedTime(_stamp, now) < BassoonMotion.GlowDecay && AboveFloor(),
            _ => false,
        };

        private double BlockSeconds => _levels?.BlockSeconds ?? BassoonMetrics.GlowBlockSamples / 44100.0;

        private static double[] Floor()
        {
            var heights = new double[BassoonMetrics.GlowBars];
            Array.Fill(heights, BassoonMetrics.GlowFloorHeight);
            return heights;
        }

        private static double Lerp(double from, double to, double k) => from + ((to - from) * k);

        private bool AboveFloor()
        {
            foreach (var height in _from)
            {
                if (height > BassoonMetrics.GlowFloorHeight + 1e-9)
                {
                    return true;
                }
            }

            return false;
        }

        // Until the block the state changed in is over, glide from where the bars were to that
        // block's level. After that the bars are wherever the song puts them.
        private void Follow(double position, double[] heights)
        {
            var t = BlockSeconds;
            var anchorBlock = (long)Math.Floor(_anchor / t);
            if ((long)Math.Floor(position / t) > anchorBlock)
            {
                Steady(position, heights);
                return;
            }

            var span = ((anchorBlock + 1) * t) - _anchor;
            var k = span <= 1e-9 ? 1 : Math.Clamp((position - _anchor) / span, 0, 1);
            for (var j = 0; j < heights.Length; j++)
            {
                heights[j] = Lerp(_from[j], Level(anchorBlock, j), k);
            }
        }

        // During block b the bars glide from block b - 1's level to block b's.
        private void Steady(double position, double[] heights)
        {
            var t = BlockSeconds;
            var block = (long)Math.Floor(position / t);
            var k = Math.Clamp((position - (block * t)) / t, 0, 1);
            for (var j = 0; j < heights.Length; j++)
            {
                heights[j] = Lerp(Level(block - 1, j), Level(block, j), k);
            }
        }

        private double Level(long block, int bar) => _levels?.Height(block, bar) ?? BassoonMetrics.GlowFloorHeight;
    }
}
