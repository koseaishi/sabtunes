namespace Sabtunes.Core.Application.Appearance;

/// <summary>
/// How the seek bar looks. The names are stored in theme files.
/// </summary>
public enum SeekStyle
{
    /// <summary>A plain line.</summary>
    Line,

    /// <summary>Loudness as bars with a faint reflection below them.</summary>
    Bars,

    /// <summary>Loudness as one solid shape, with the peaks paler around it.</summary>
    Solid,

    /// <summary>Loudness as bars that stand on the bottom edge.</summary>
    Rising,

    /// <summary>The left side above the middle, the right side below it.</summary>
    LeftRight,

    /// <summary>Bass, middle and treble drawn over each other.</summary>
    Layers,
}
