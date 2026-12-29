using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Tags;
using TagLib;
using TagLib.Id3v2;

namespace Sabtunes.Infrastructure.Tags;

/// <summary>
/// Which of the pictures in a music file is its cover. Files can also hold a back cover, booklet pages and so on, and
/// TagLib# lists other attachments with them, such as the cue points that DJ programs keep in MP3 files.
/// </summary>
internal static class EmbeddedCover
{
    /// <summary>Finds the cover: the front cover, else the first picture.</summary>
    /// <param name="pictures">The file's pictures.</param>
    /// <returns>The cover, or <see langword="null"/> when there are no pictures.</returns>
    public static IPicture? Find(IPicture[] pictures) =>
        Array.Find(pictures, picture => picture.Type == PictureType.FrontCover)
        ?? Array.Find(pictures, picture => !IsAttachment(picture));

    /// <summary>Puts another picture in place of the cover, or takes it out, and keeps the other pictures.</summary>
    /// <param name="pictures">The file's pictures.</param>
    /// <param name="image">The new cover, or <see langword="null"/> for none.</param>
    /// <returns>The pictures to store.</returns>
    /// <exception cref="TagWriteException">The picture is not one that music files can hold.</exception>
    public static IPicture[] Replace(IPicture[] pictures, byte[]? image)
    {
        var current = Find(pictures);
        var others = pictures.Where(picture => picture != current);
        if (image is null)
        {
            return others.ToArray();
        }

        var mimeType = FileCover.FindMimeType(image)
            ?? throw new TagWriteException(Phrase.Of("Only JPEG and PNG pictures can be stored in music files."));
        var cover = new Picture(new ByteVector(image)) { Type = PictureType.FrontCover, MimeType = mimeType };
        return [cover, .. others];
    }

    // The type alone does not tell: covers in MP4 files can have the same one, when TagLib# does not know the picture.
    private static bool IsAttachment(IPicture picture) => picture is AttachmentFrame { Type: PictureType.NotAPicture };
}
