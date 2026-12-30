using System.Windows;

namespace Sabtunes.App.Views;

/// <summary>
/// Leaves out what the playlist page can do without while it is narrow, such as beside an open album in a small window.
/// The names of the songs and of the playlist would be cut off after a letter or two.
/// </summary>
internal sealed class NarrowPlaylist
{
    private const double LeastWholeWidth = 420;

    // Resources of the page come before the theme's, for the header and every row alike.
    private static readonly Dictionary<string, object> Replacements = new()
    {
        ["PlaylistAlbumColumnWidth"] = new GridLength(0),
        ["PlaylistPlaysColumnWidth"] = new GridLength(0),
        ["WholePlaylistVisibility"] = Visibility.Collapsed,
    };

    private readonly FrameworkElement _page;
    private bool _isNarrow;

    /// <summary>Starts following the width of the page.</summary>
    /// <param name="page">The playlist page.</param>
    public NarrowPlaylist(FrameworkElement page)
    {
        _page = page;
        _page.SizeChanged += OnSizeChanged;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var isNarrow = e.NewSize.Width < LeastWholeWidth;
        if (isNarrow == _isNarrow)
        {
            return;
        }

        _isNarrow = isNarrow;
        foreach (var (key, value) in Replacements)
        {
            if (isNarrow)
            {
                _page.Resources[key] = value;
            }
            else
            {
                _page.Resources.Remove(key);
            }
        }
    }
}
