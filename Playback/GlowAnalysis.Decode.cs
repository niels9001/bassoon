using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace Zune;

internal static partial class GlowAnalysis
{
    // Decoded songs are written here briefly. A cancelled decode can leave its file locked for
    // a moment, so later runs sweep anything stale.
    private static readonly string s_scratch = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ReactorZune", "Glow");
    private static readonly TimeSpan s_stale = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Decodes a song to 16-bit PCM at its own sample rate and channel count, then measures it.
    /// Keeping the source rate keeps the blocks on the player's timeline, and keeping both
    /// channels lets the mix to mono happen here, with known weights.
    /// </summary>
    private static async Task<GlowLevels> AnalyseFileAsync(string path, CancellationToken cancel)
    {
        var source = await StorageFile.GetFileFromPathAsync(path).AsTask(cancel).ConfigureAwait(false);
        var input = await MediaEncodingProfile.CreateFromFileAsync(source).AsTask(cancel).ConfigureAwait(false);
        var rate = input.Audio?.SampleRate ?? 0;
        var channels = input.Audio?.ChannelCount ?? 0;
        if (rate == 0 || channels == 0)
        {
            throw new InvalidDataException("The file has no audio stream.");
        }

        var profile = MediaEncodingProfile.CreateWav(AudioEncodingQuality.High);
        profile.Audio = AudioEncodingProperties.CreatePcm(rate, Math.Min(channels, 2u), 16);

        Directory.CreateDirectory(s_scratch);
        SweepScratch();
        var folder = await StorageFolder.GetFolderFromPathAsync(s_scratch).AsTask(cancel).ConfigureAwait(false);
        var target = await folder.CreateFileAsync($"glow-{Guid.NewGuid():N}.wav", CreationCollisionOption.GenerateUniqueName)
            .AsTask(cancel).ConfigureAwait(false);
        try
        {
            var prepared = await new MediaTranscoder().PrepareFileTranscodeAsync(source, target, profile)
                .AsTask(cancel).ConfigureAwait(false);
            if (!prepared.CanTranscode)
            {
                throw new InvalidDataException($"The audio can't be decoded ({prepared.FailureReason}).");
            }

            await prepared.TranscodeAsync().AsTask(cancel).ConfigureAwait(false);
            using var stream = new FileStream(
                target.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan);
            return Measure(stream, cancel);
        }
        finally
        {
            TryDelete(target.Path);
        }
    }

    private static void SweepScratch()
    {
        var cutoff = DateTime.UtcNow - s_stale;
        foreach (var file in Directory.EnumerateFiles(s_scratch, "glow-*.wav"))
        {
            if (File.GetLastWriteTimeUtc(file) < cutoff)
            {
                TryDelete(file);
            }
        }
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Still locked by a cancelled decode; a later sweep removes it.
        }
    }
}
