namespace Sabtunes.Core.Application.Artwork;

/// <summary>
/// The outcome of saving a thumbnail.
/// </summary>
public enum ThumbnailSaveResult
{
    /// <summary>The thumbnail was written.</summary>
    Saved,

    /// <summary>The cover image is corrupt or in an unsupported format; retrying will not help.</summary>
    ImageUndecodable,

    /// <summary>The thumbnail could not be written (disk full, file locked); worth retrying later.</summary>
    WriteFailed,
}
