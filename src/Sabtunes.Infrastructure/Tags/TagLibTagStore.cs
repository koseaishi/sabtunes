using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Tags;
using TagLib;
using File = System.IO.File;

namespace Sabtunes.Infrastructure.Tags;

/// <summary>
/// Edits tags with TagLib#. All work is done on a copy beside the file, which replaces the file once it is complete
/// and was read back.
/// </summary>
internal sealed partial class TagLibTagStore : ITagStore
{
    // Not audio extensions, so a scan never takes these for songs.
    private const string WorkingCopyExtension = ".sabtunes-new";
    private const string PreviousExtension = ".sabtunes-old";

    // How TagLib# names a format that it would otherwise tell from the file extension.
    private const string FormatPrefix = "taglib/";

    // Formats that keep no exact length are measured again from the tagged copy, which can differ by a frame.
    private static readonly TimeSpan DurationTolerance = TimeSpan.FromMilliseconds(500);

    private readonly ILogger<TagLibTagStore> _logger;

    static TagLibTagStore()
    {
        // Genres as words: many programs show the number codes TagLib# would write to MP3 files as they are.
        TagLib.Id3v2.Tag.UseNumericGenres = false;
    }

    public TagLibTagStore(ILogger<TagLibTagStore> logger)
    {
        _logger = logger;
    }

    public FileTags Read(string path)
    {
        try
        {
            using var file = TagLib.File.Create(path);
            return new FileTags(ReadValues(file), EmbeddedCover.Find(file.Tag.Pictures)?.Data.Data);
        }
        catch (Exception ex) when (TagLibTagReader.IsUnreadableFile(ex))
        {
            throw new TagReadException(path, ex.Message, ex);
        }
    }

    public void Write(string path, TagEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);

        var copy = path + WorkingCopyExtension;
        try
        {
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly))
            {
                throw new TagWriteException(Phrase.Of("The file is read-only."));
            }

            File.Copy(path, copy, overwrite: true);
            WriteCopy(path, copy, edit);
            FlushToDisk(copy);
            Swap(path, copy);
        }
        catch (Exception ex) when (TagLibTagReader.IsUnreadableFile(ex))
        {
            throw new TagWriteException(ex.Message, ex);
        }
        finally
        {
            // Without the file itself, the copy is the song.
            if (File.Exists(path))
            {
                DeleteLeftover(copy);
            }
        }
    }

    private static void WriteCopy(string path, string copy, TagEdit edit)
    {
        var format = FormatPrefix + Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
        TimeSpan duration;
        using (var file = TagLib.File.Create(copy, format, ReadStyle.Average))
        {
            if (!file.Writeable || file.PossiblyCorrupt)
            {
                throw new TagWriteException(Phrase.Of("The file looks damaged, so it was left alone."));
            }

            duration = file.Properties?.Duration ?? TimeSpan.Zero;
            foreach (var (field, value) in edit.Values)
            {
                SetValue(file, field, value);
            }

            if (edit.Cover is { } cover)
            {
                file.Tag.Pictures = EmbeddedCover.Replace(file.Tag.Pictures, cover.Image);
            }

            file.Save();
        }

        using var written = TagLib.File.Create(copy, format, ReadStyle.Average);
        var writtenDuration = written.Properties?.Duration ?? TimeSpan.Zero;
        if (written.PossiblyCorrupt || (writtenDuration - duration).Duration() > DurationTolerance)
        {
            throw new TagWriteException(Phrase.Of("The changed copy did not read back correctly, so the file was left alone."));
        }
    }

    // The original is deleted right after the swap, so a power cut must not find the copy still in memory.
    private static void FlushToDisk(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Read);
        stream.Flush(flushToDisk: true);
    }

    // Works while the file is playing: the player goes on reading the previous file until it lets go of it. Unlike
    // moving the copy over it, this also keeps the file's creation date and permissions.
    private void Swap(string path, string copy)
    {
        var previous = path + PreviousExtension;
        try
        {
            File.Replace(copy, path, previous, ignoreMetadataErrors: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && !File.Exists(path) && File.Exists(previous))
        {
            PutBack(previous, path);
            throw;
        }

        DeleteLeftover(previous);
    }

    private static void PutBack(string previous, string path)
    {
        try
        {
            File.Move(previous, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new TagWriteException(Phrase.With("The song is safe but could not be renamed back. It is now called {0}.", Path.GetFileName(previous)), ex);
        }
    }

    private void DeleteLeftover(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogLeftoverNotDeleted(path, ex.Message);
        }
    }

    private static Dictionary<TagField, string> ReadValues(TagLib.File file) => new()
    {
        [TagField.Title] = file.Tag.Title ?? "",
        [TagField.Artist] = ArtistTags.ReadPerformers(file),
        [TagField.AlbumArtist] = ArtistTags.ReadAlbumArtists(file),
        [TagField.Album] = file.Tag.Album ?? "",
        [TagField.Genre] = TagText.Join(file.Tag.Genres),
        [TagField.Year] = TagText.FromNumber(file.Tag.Year),
        [TagField.TrackNumber] = TagText.FromNumber(file.Tag.Track),
        [TagField.DiscNumber] = TagText.FromNumber(file.Tag.Disc),
    };

    private static void SetValue(TagLib.File file, TagField field, string value)
    {
        var tag = file.Tag;
        switch (field)
        {
            case TagField.Title:
                tag.Title = NullIfEmpty(value);
                break;
            case TagField.Artist:
                tag.Performers = ArtistTags.Split(file, value);
                break;
            case TagField.AlbumArtist:
                tag.AlbumArtists = ArtistTags.Split(file, value);
                break;
            case TagField.Album:
                tag.Album = NullIfEmpty(value);
                break;
            case TagField.Genre:
                tag.Genres = TagText.Split(value);
                break;
            case TagField.Year:
                tag.Year = TagText.ToNumber(value);
                break;
            case TagField.TrackNumber:
                tag.Track = TagText.ToNumber(value);
                break;
            case TagField.DiscNumber:
                tag.Disc = TagText.ToNumber(value);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(field), field, "Not an editable tag.");
        }
    }

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not delete the leftover file {Path}: {Reason}")]
    private partial void LogLeftoverNotDeleted(string path, string reason);
}
