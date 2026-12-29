using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Languages;

namespace Sabtunes.App.ViewModels.Studio;

/// <summary>
/// One theme parameter in the Theme Studio: its label, help, value and reset. Subclasses add the typed
/// value their editor binds to.
/// </summary>
public abstract partial class ParameterViewModel : ObservableObject
{
    private readonly IThemeEditor _editor;
    private bool _isRefreshing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsModified))]
    private string _value;

    protected ParameterViewModel(ThemeParameter parameter, IThemeEditor editor, Theme theme)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        ArgumentNullException.ThrowIfNull(theme);

        Parameter = parameter;
        _editor = editor;
        _value = theme.GetValue(parameter.Key);
    }

    public ThemeParameter Parameter { get; }

    public string Label => Phrase.Of(Parameter.Label);

    public string Tip => HasTip ? Phrase.Of(Parameter.Tip) : "";

    public bool HasTip => Parameter.Tip.Length > 0;

    /// <summary>Gets whether the value differs from the default, which shows the reset button.</summary>
    public bool IsModified => Value != Parameter.DefaultValue;

    /// <summary>Gets the words a Theme Studio search matches against. The English ones find it too.</summary>
    public string SearchText => string.Join(' ', Headline, Label, Tip, Parameter.Section, Parameter.Group, Parameter.Label, Parameter.Tip, Parameter.Key);

    /// <summary>Gets where it belongs, for the results of a search.</summary>
    public string Headline => $"{Phrase.Of(Parameter.Section)} · {Phrase.Of(Parameter.Group)}";

    /// <summary>Takes the value from the theme without writing it back.</summary>
    /// <param name="theme">The theme in use.</param>
    public void Refresh(Theme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);

        var value = theme.GetValue(Parameter.Key);
        if (value == Value)
        {
            return;
        }

        _isRefreshing = true;
        try
        {
            Value = value;
            OnValueRefreshed();
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    /// <summary>Called after <see cref="Value"/> took a new value from the theme; update typed properties here.</summary>
    protected abstract void OnValueRefreshed();

    /// <summary>Writes a new value to the theme, unless it is the theme refreshing this editor.</summary>
    /// <param name="value">The value in theme-file form.</param>
    protected void Commit(string value)
    {
        if (!_isRefreshing)
        {
            _editor.SetValue(Parameter.Key, value);
        }
    }

    /// <summary>Gets the editor, for subclasses that share state such as recent colours.</summary>
    protected IThemeEditor Editor => _editor;

    [RelayCommand]
    private void Reset() => _editor.ResetValue(Parameter.Key);
}
