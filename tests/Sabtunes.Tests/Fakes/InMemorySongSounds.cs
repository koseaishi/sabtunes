using Sabtunes.Core.Application.Sound;

namespace Sabtunes.Tests.Fakes;

/// <summary>Sounds of songs kept in memory.</summary>
internal sealed class InMemorySongSounds : ISongSoundRepository
{
    private readonly Dictionary<string, MeasuredSong> _songs = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets the files of the library.</summary>
    public List<SongFile> Files { get; } = [];

    public IReadOnlyDictionary<string, SongSound> GetSounds() => _songs.Values
        .Where(song => song.Sound is not null)
        .ToDictionary(
            song => song.File.Path,
            song => song.Sound ?? throw new InvalidOperationException("Filtered out above."),
            StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<SongFile> GetUnmeasured() =>
        Files.Where(file => !_songs.TryGetValue(file.Path, out var song) || song.File != file).ToList();

    public IReadOnlyDictionary<string, Half[]> GetTagScores() => _songs.Values
        .Where(song => song.TagScores is { Count: > 0 })
        .ToDictionary(
            song => song.File.Path,
            song => (song.TagScores ?? []).Select(score => (Half)score).ToArray(),
            StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<SongFile> GetUntagged() =>
        Files.Where(file => !_songs.TryGetValue(file.Path, out var song) || song.File != file || song.TagScores is null).ToList();

    public void Save(IReadOnlyCollection<MeasuredSong> songs)
    {
        foreach (var song in songs)
        {
            _songs[song.File.Path] = song;
        }
    }
}
