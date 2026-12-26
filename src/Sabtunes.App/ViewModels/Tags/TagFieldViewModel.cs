using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Tags;

namespace Sabtunes.App.ViewModels.Tags;

/// <summary>
/// One tag in the editor. Only a field the user changed is written, so songs that differ keep their own values.
/// </summary>
public sealed partial class TagFieldViewModel : ObservableObject
{
    private const string MixedHint = "(different values)";
    private const string ClearedHint = "(will be removed)";

    // Null while the songs have different values.
    private readonly string? _original;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChanged))]
    [NotifyPropertyChangedFor(nameof(IsValid))]
    [NotifyPropertyChangedFor(nameof(CanClear))]
    [NotifyPropertyChangedFor(nameof(Hint))]
    private string _text;

    // An empty box means "leave them" while the songs differ, so removing the tag from all is a step of its own.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChanged))]
    [NotifyPropertyChangedFor(nameof(CanClear))]
    [NotifyPropertyChangedFor(nameof(Hint))]
    private bool _isCleared;

    public TagFieldViewModel(TagField field, string label, string? value)
    {
        Field = field;
        Label = label;
        _original = value;
        _text = value ?? "";
    }

    public TagField Field { get; }

    public string Label { get; }

    // Blanks or a zero typed over different values are no value, and must not remove them all.
    public bool IsChanged => _original is null
        ? IsCleared || !TagText.TryNormalize(Field, Text, out var value) || value.Length > 0
        : !string.Equals(Text, _original, StringComparison.Ordinal);

    public bool IsValid => !IsChanged || TagText.TryNormalize(Field, Text, out _);

    public bool CanClear => _original is null && Text.Length == 0 && !IsCleared;

    public string Hint => _original is not null ? "" : IsCleared ? ClearedHint : MixedHint;

    /// <summary>Gets the value to write.</summary>
    /// <returns>The tidied text.</returns>
    public string GetValue() => TagText.TryNormalize(Field, Text, out var value)
        ? value
        : throw new InvalidOperationException($"{Field} is not valid.");

    [RelayCommand]
    private void Clear() => IsCleared = true;

    [RelayCommand]
    private void Undo()
    {
        IsCleared = false;
        Text = _original ?? "";
    }

    partial void OnTextChanged(string value)
    {
        if (value.Length > 0)
        {
            IsCleared = false;
        }
    }
}
