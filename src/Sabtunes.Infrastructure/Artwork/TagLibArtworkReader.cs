using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Infrastructure.Tags;
using TagLib;

namespace Sabtunes.Infrastructure.Artwork;

/// <summary>
/// Reads album covers: a cover the user chose, else the embedded front cover, else the best image found around
/// the track (see <see cref="CoverFinder"/>).
/// </summary>
internal sealed partial class TagLibArtworkReader : IArtworkReader
{
    private readonly ICoverOverrideStore _overrides;
    private readonly ILogger<TagLibArtworkReader> _logger;

    public TagLibArtworkReader(ICoverOverrideStore overrides, ILogger<TagLibArtworkReader> logger)
    {
        _overrides = overrides;
        _logger = logger;
    }

    public byte[]? ReadCover(string trackPath)
    {
        if (Path.GetDirectoryName(trackPath) is { } folder && _overrides.Find(folder) is { } chosen
            && ReadImageFile(chosen) is { } chosenCover)
        {
            return chosenCover;
        }

        var (embedded, albumTitle) = ReadEmbeddedCover(trackPath);
        return embedded ?? ReadFolderCover(trackPath, albumTitle);
    }

    // Also returns the album title, read from the same open file, to match cover files named after it.
    private (byte[]? Cover, string? AlbumTitle) ReadEmbeddedCover(string trackPath)
    {
        try
        {
            using var file = TagLib.File.Create(trackPath);
            var pictures = file.Tag.Pictures;
            if (pictures.Length == 0)
            {
                return (null, file.Tag.Album);
            }

            var cover = Array.Find(pictures, picture => picture.Type == PictureType.FrontCover) ?? pictures[0];
            return (cover.Data.Data, file.Tag.Album);
        }
        catch (Exception ex) when (TagLibTagReader.IsUnreadableFile(ex))
        {
            LogEmbeddedCoverUnreadable(trackPath, ex.Message);
            return (null, null);
        }
    }

    private byte[]? ReadFolderCover(string trackPath, string? albumTitle)
    {
        var candidates = FolderCoverSearch.FindCandidates(trackPath, out var albumFolderName);
        foreach (var path in CoverFinder.Rank(candidates, albumTitle, albumFolderName))
        {
            if (ReadImageFile(path) is { } cover)
            {
                return cover;
            }
        }

        return null;
    }

    private byte[]? ReadImageFile(string path)
    {
        try
        {
            return System.IO.File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogCoverFileUnreadable(path, ex.Message);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read embedded cover from {Path}: {Reason}")]
    private partial void LogEmbeddedCoverUnreadable(string path, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read cover file {Path}: {Reason}")]
    private partial void LogCoverFileUnreadable(string path, string reason);
}
