using Sabtunes.Core.Application.Sound;

namespace Sabtunes.Tests.Fakes;

/// <summary>
/// Decodes made-up songs: every path in <see cref="Songs"/> gives its samples, any other cannot be read.
/// </summary>
internal sealed class FakeAudioDecoder : IAudioDecoder
{
    private int _openCount;

    public Dictionary<string, FakeSong> Songs { get; } = new(StringComparer.OrdinalIgnoreCase);

    public int OpenCount => Volatile.Read(ref _openCount);

    public IDecodedAudio? TryOpen(string path)
    {
        Interlocked.Increment(ref _openCount);
        return Songs.TryGetValue(path, out var song) ? new Reader(song) : null;
    }

    /// <summary>A song given by its left and right level at every moment.</summary>
    internal sealed record FakeSong(double Seconds, Func<double, (double Left, double Right)> SampleAt)
    {
        public int SampleRate { get; init; } = 44100;

        /// <summary>Gets how long the file claims to be, when that is not the truth.</summary>
        public double? ClaimedSeconds { get; init; }

        /// <summary>Gets a value indicating whether its end is an error.</summary>
        public bool HasFailed { get; init; }

        public static FakeSong Tone(double seconds, double frequency, double level = 1) => new(seconds, time =>
        {
            var sample = level * Math.Sin(2 * Math.PI * frequency * time);
            return (sample, sample);
        });
    }

    private sealed class Reader(FakeSong song) : IDecodedAudio
    {
        private long _frame;

        public int SampleRate => song.SampleRate;

        public TimeSpan Length => TimeSpan.FromSeconds(song.ClaimedSeconds ?? song.Seconds);

        public bool HasFailed => song.HasFailed;

        public bool TrySeek(TimeSpan position)
        {
            _frame = (long)(position.TotalSeconds * song.SampleRate);
            return !song.HasFailed;
        }

        public int Read(Span<float> stereo)
        {
            var last = (long)(song.Seconds * song.SampleRate);
            var count = 0;
            for (; count + 1 < stereo.Length && _frame < last; count += 2)
            {
                var (left, right) = song.SampleAt((double)_frame++ / song.SampleRate);
                (stereo[count], stereo[count + 1]) = ((float)left, (float)right);
            }

            return count;
        }

        public void Dispose()
        {
        }
    }
}
