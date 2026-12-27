using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using Sabtunes.App.ViewModels.Plugins;

namespace Sabtunes.App.Views;

/// <summary>
/// The last section of a context menu: what plugins added, below a line of its own. Without any, both are gone.
/// Set <c>Entries</c> on the menu.
/// </summary>
public sealed class PluginMenuSection
{
    /// <summary>Identifies the attached <c>Entries</c> property.</summary>
    public static readonly DependencyProperty EntriesProperty = DependencyProperty.RegisterAttached(
        "Entries",
        typeof(ObservableCollection<PluginMenuEntryViewModel>),
        typeof(PluginMenuSection),
        new PropertyMetadata(OnEntriesChanged));

    private readonly ContextMenu _menu;
    private readonly ObservableCollection<PluginMenuEntryViewModel> _entries;
    private readonly List<Control> _shown = [];

    private PluginMenuSection(ContextMenu menu, ObservableCollection<PluginMenuEntryViewModel> entries)
    {
        _menu = menu;
        _entries = entries;

        // The menus and the entries both live as long as the main window, so the subscription is never removed.
        _entries.CollectionChanged += (_, _) => Rebuild();
        Rebuild();
    }

    /// <summary>Gets the entries shown in a menu.</summary>
    /// <param name="menu">The menu.</param>
    /// <returns>The entries.</returns>
    public static ObservableCollection<PluginMenuEntryViewModel>? GetEntries(ContextMenu menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        return (ObservableCollection<PluginMenuEntryViewModel>?)menu.GetValue(EntriesProperty);
    }

    /// <summary>Sets the entries shown in a menu; once per menu.</summary>
    /// <param name="menu">The menu.</param>
    /// <param name="entries">The entries; later changes are followed.</param>
    public static void SetEntries(ContextMenu menu, ObservableCollection<PluginMenuEntryViewModel>? entries)
    {
        ArgumentNullException.ThrowIfNull(menu);
        menu.SetValue(EntriesProperty, entries);
    }

    private static void OnEntriesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ContextMenu menu && e.NewValue is ObservableCollection<PluginMenuEntryViewModel> entries)
        {
            _ = new PluginMenuSection(menu, entries);
        }
    }

    private void Rebuild()
    {
        foreach (var control in _shown)
        {
            _menu.Items.Remove(control);
        }

        _shown.Clear();
        if (_entries.Count > 0)
        {
            _shown.Add(new Separator());
            _shown.AddRange(_entries.Select(CreateItem));
        }

        foreach (var control in _shown)
        {
            _menu.Items.Add(control);
        }
    }

    private MenuItem CreateItem(PluginMenuEntryViewModel entry)
    {
        var item = new MenuItem { Header = entry.Title };
        item.Click += (_, _) =>
        {
            var picked = MenuSelection.Of(_menu);
            if (picked.Length > 0 && entry.RunCommand.CanExecute(picked))
            {
                entry.RunCommand.Execute(picked);
            }
        };
        return item;
    }
}
