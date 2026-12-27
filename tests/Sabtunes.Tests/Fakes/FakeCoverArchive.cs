using Sabtunes.Plugins.CoverSearch;

namespace Sabtunes.Tests.Fakes;

/// <summary>An archive with the covers a test puts in.</summary>
internal sealed class FakeCoverArchive : ICoverArchive
{
    /// <summary>Gets the releases found by every search, with their picture or null when they have none.</summary>
    public List<(FoundCover Cover, byte[]? Picture)> Releases { get; } = [];

    public List<string> Searches { get; } = [];

    public bool IsUnreachable { get; set; }

    /// <summary>Gets or sets the size of every cover; null fails like a busy archive.</summary>
    public PictureSize? Size { get; set; } = new(1200, 1190);

    /// <summary>Gets or sets what full-size downloads wait for.</summary>
    public Task FullGate { get; set; } = Task.CompletedTask;

    /// <summary>Gets or sets what searches wait for, even when they are cancelled.</summary>
    public Task SearchGate { get; set; } = Task.CompletedTask;

    public void Add(string title, byte[]? picture) =>
        Releases.Add((new FoundCover(Guid.NewGuid(), title, "Artist", "2000"), picture));

    public async Task<IReadOnlyList<FoundCover>> SearchAsync(string artist, string album, CancellationToken cancellationToken)
    {
        Searches.Add($"{artist}/{album}");
        await SearchGate;
        return IsUnreachable ? throw new CoverArchiveException("Busy.") : Releases.Select(release => release.Cover).ToList();
    }

    public Task<PictureSize?> MeasureAsync(FoundCover cover, CancellationToken cancellationToken) =>
        Size is null ? throw new CoverArchiveException("Busy.") : Task.FromResult<PictureSize?>(Size);

    public async Task<byte[]?> DownloadAsync(FoundCover cover, CoverSize size, CancellationToken cancellationToken)
    {
        if (size == CoverSize.Full)
        {
            if (IsUnreachable)
            {
                throw new CoverArchiveException("Busy.");
            }

            await FullGate.WaitAsync(cancellationToken);
        }

        return Releases.Single(release => release.Cover == cover).Picture;
    }
}
