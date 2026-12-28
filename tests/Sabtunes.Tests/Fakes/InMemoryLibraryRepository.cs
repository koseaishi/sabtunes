using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Fakes;

internal sealed class InMemoryLibraryRepository : ILibraryRepository
{
    public Dictionary<string, Track> Tracks { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<long, IReadOnlyList<Track>> AlbumTracks { get; } = [];

    public List<AlbumArtworkSource> AlbumsNeedingArtwork { get; } = [];

    public List<AlbumArtworkSource> ArtworkChecked { get; } = [];

    public int RebuildCount { get; private set; }

    public void Initialize()
    {
    }

    public IReadOnlyDictionary<string, FileStamp> GetFileStamps() =>
        Tracks.Values.ToDictionary(
            track => track.Path,
            track => new FileStamp(track.SizeBytes, track.ModifiedUtc),
            StringComparer.OrdinalIgnoreCase);

    public void UpsertTracks(IReadOnlyCollection<Track> tracks)
    {
        foreach (var track in tracks)
        {
            Tracks[track.Path] = track;
        }
    }

    public void RemoveTracks(IReadOnlyCollection<string> paths)
    {
        foreach (var path in paths)
        {
            Tracks.Remove(path);
        }
    }

    public void RebuildAlbums(DateTime nowUtc) => RebuildCount++;

    public List<AlbumSummary> Albums { get; } = [];

    public IReadOnlyList<AlbumSummary> GetAlbums() => Albums;

    public IReadOnlyList<Track> GetAllTracks() => Tracks.Values.ToList();

    public IReadOnlyDictionary<long, string> GetAlbumTrackText() => new Dictionary<long, string>();

    public IReadOnlyList<long> GetAlbumIdsWithSongsBy(string artist) => [];

    public IReadOnlyList<Track> GetAlbumTracks(long albumId) => AlbumTracks.GetValueOrDefault(albumId, []);

    public IReadOnlyList<Track> GetTracksByPath(IReadOnlyList<string> paths) =>
        paths.Where(Tracks.ContainsKey).Select(path => Tracks[path]).ToList();

    public IReadOnlyList<AlbumArtworkSource> GetAlbumsNeedingArtwork() => AlbumsNeedingArtwork.ToList();

    public void MarkArtworkChecked(IReadOnlyCollection<AlbumArtworkSource> albums) => ArtworkChecked.AddRange(albums);

    public List<long> ArtworkReset { get; } = [];

    public void ResetArtworkChecked(IReadOnlyCollection<long> albumIds) => ArtworkReset.AddRange(albumIds);
}
