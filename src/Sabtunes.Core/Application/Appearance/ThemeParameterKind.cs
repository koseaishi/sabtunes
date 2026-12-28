namespace Sabtunes.Core.Application.Appearance;

/// <summary>
/// What kind of value a theme parameter holds, and so which editor the Theme Studio shows for it.
/// </summary>
public enum ThemeParameterKind
{
    /// <summary>A colour, stored as hex.</summary>
    Color,

    /// <summary>A number within a range (sizes, spacing, corner radii).</summary>
    Number,

    /// <summary>One of a few named options.</summary>
    Choice,

    /// <summary>On or off.</summary>
    Toggle,

    /// <summary>A font family name.</summary>
    Font,
}
