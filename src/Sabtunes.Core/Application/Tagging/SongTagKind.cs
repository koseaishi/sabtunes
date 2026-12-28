namespace Sabtunes.Core.Application.Tagging;

/// <summary>
/// What a <see cref="SongTag"/> is about.
/// </summary>
public enum SongTagKind
{
    /// <summary>The kind of music.</summary>
    Style,

    /// <summary>The mood, or what the music would go with.</summary>
    Mood,

    /// <summary>An instrument that plays.</summary>
    Instrument,
}
