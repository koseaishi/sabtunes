using System.Windows;

namespace Sabtunes.App.Views;

/// <summary>
/// Carries a binding into places outside the window's tree, such as context menus, which otherwise only see
/// their own list's data context. Put one in resources with <c>Data="{Binding}"</c> and bind through it.
/// </summary>
public sealed class BindingProxy : Freezable
{
    /// <summary>Identifies the <see cref="Data"/> property.</summary>
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(object), typeof(BindingProxy));

    /// <summary>Gets or sets the carried value.</summary>
    public object? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    protected override Freezable CreateInstanceCore() => new BindingProxy();
}
