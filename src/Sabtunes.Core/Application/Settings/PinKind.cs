namespace Sabtunes.Core.Application.Settings;

/// <summary>
/// What a <see cref="Pin"/> stands for. Saved by number, so the order must stay.
/// </summary>
public enum PinKind
{
    /// <summary>An album.</summary>
    Album,

    /// <summary>A playlist.</summary>
    Playlist,
}
