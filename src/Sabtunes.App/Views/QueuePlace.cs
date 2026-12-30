using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Sabtunes.App.ViewModels;

namespace Sabtunes.App.Views;

/// <summary>
/// Puts the queue where it can be seen: in the right panel, or on the page with the playing song while that covers the
/// panel. It is the same list everywhere, so its place and what is selected stay.
/// </summary>
internal sealed class QueuePlace
{
    private readonly NowPlayingPageViewModel _page;
    private readonly Border _panel;
    private readonly Border _pageSide;
    private readonly UIElement _queue;
    private Border _place;

    public QueuePlace(NowPlayingPageViewModel page, Border panel, Border pageSide)
    {
        _page = page;
        _panel = panel;
        _pageSide = pageSide;
        _place = panel;
        _queue = panel.Child;
        _page.PropertyChanged += OnPageChanged;
        Update();
    }

    private void OnPageChanged(object? sender, PropertyChangedEventArgs e) => Update();

    private void Update()
    {
        var place = _page.IsOpen ? _pageSide : _panel;
        if (place != _place)
        {
            // Out of the old place first: an element can only have one parent.
            _place.Child = null;
            _place = place;
            _place.Child = _queue;
        }
    }
}
