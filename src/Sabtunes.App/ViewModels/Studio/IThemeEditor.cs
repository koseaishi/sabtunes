namespace Sabtunes.App.ViewModels.Studio;

/// <summary>
/// What a parameter editor in the Theme Studio may do to the theme.
/// </summary>
public interface IThemeEditor
{
    /// <summary>Changes a value (one undo step, merged with quick edits to the same parameter).</summary>
    /// <param name="key">The parameter key.</param>
    /// <param name="value">The value in theme-file form.</param>
    void SetValue(string key, string value);

    /// <summary>Puts a value back to its default.</summary>
    /// <param name="key">The parameter key.</param>
    void ResetValue(string key);

    /// <summary>Gets the swatches offered by every colour picker.</summary>
    StudioPalette Palette { get; }
}
