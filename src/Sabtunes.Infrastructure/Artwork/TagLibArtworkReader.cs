using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Infrastructure.Tags;
using TagLib;

namespace Sabtunes.Infrastructure.Artwork;

/// <summary>
/// Reads album covers from embedded tags, falling back to image files next to the track.
/// </summary>
internal sealed partial class TagLibArtworkReader : IArtworkReader
{
    // Checked in this order; the first match wins.
    private static readonly string[] CoverFileNames = ["cover", "folder", "front"];
    private static readonly string[] CoverFileExtensions = [".jpg", ".jpeg", ".png"];

    private readonly ILogger<TagLibArtworkReader> _logger;

    public TagLibArtworkReader(ILogger<TagLibArtworkReader> logger)
    {
        _logger = logger;
    }

    public byte[]? ReadCover(string trackPath) =>
        ReadEmbeddedCover(trackPath) ?? ReadFolderCover(trackPath);

    private byte[]? ReadEmbeddedCover(string trackPath)
    {
        try
        {
            using var file = TagLib.File.Create(trackPath);
            var pictures = file.Tag.Pictures;
            if (pictures.Length == 0)
            {
                return null;
            }

            var cover = Array.Find(pictures, picture => picture.Type == PictureType.FrontCover) ?? pictures[0];
            return cover.Data.Data;
        }
        catch (Exception ex) when (TagLibTagReader.IsUnreadableFile(ex))
        {
            LogEmbeddedCoverUnreadable(trackPath, ex.Message);
            return null;
        }
    }

    private byte[]? ReadFolderCover(string trackPath)
    {
        var folder = Path.GetDirectoryName(trackPath);
        if (folder is null)
        {
            return null;
        }

        foreach (var name in CoverFileNames)
        {
            foreach (var extension in CoverFileExtensions)
            {
                var candidate = Path.Join(folder, name + extension);
                if (System.IO.File.Exists(candidate))
                {
                    return ReadImageFile(candidate);
                }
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
