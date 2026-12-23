using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.ViewModels.Studio;

/// <summary>
/// A colour parameter: a swatch that opens the colour picker, and a hex field.
/// </summary>
public sealed partial class ColorParameterViewModel : ParameterViewModel
{
    [ObservableProperty]
    private ThemeColor _color;

    [ObservableProperty]
    private string _hex;

    [ObservableProperty]
    private bool _isPickerOpen;

    // While the user types in the hex field, the field is theirs: writing the canonical text back would turn
    // "#123" (on the way to "#123456") into "#112233" and move the caret.
    private bool _isTypingHex;

    public ColorParameterViewModel(ThemeParameter parameter, IThemeEditor editor, Theme theme)
        : base(parameter, editor, theme)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        ArgumentNullException.ThrowIfNull(theme);

        _color = theme.GetColor(parameter.Key);
        _hex = _color.ToString();
    }

    public StudioPalette Palette => Editor.Palette;

    /// <summary>Tidies the hex field into its canonical form once the user leaves it.</summary>
    public void FinishHexEdit()
    {
        _isTypingHex = false;
        Hex = Color.ToString();
    }

    protected override void OnValueRefreshed()
    {
        if (ThemeColor.TryParse(Value, out var color))
        {
            Color = color;
            if (!_isTypingHex)
            {
                Hex = color.ToString();
            }
        }
    }

    partial void OnColorChanged(ThemeColor value)
    {
        var text = value.ToString();
        if (!_isTypingHex)
        {
            Hex = text;
        }

        Commit(text);
    }

    // Typed hex applies as soon as it is a whole colour; partial text waits.
    partial void OnHexChanged(string value)
    {
        if (ThemeColor.TryParse(value, out var parsed) && parsed != Color)
        {
            _isTypingHex = true;
            try
            {
                Color = parsed;
            }
            finally
            {
                _isTypingHex = false;
            }
        }
    }

    partial void OnIsPickerOpenChanged(bool value)
    {
        if (!value)
        {
            Palette.Remember(Color);
        }
    }

    [RelayCommand]
    private void ApplySwatch(ThemeColor color) => Color = color;
}
