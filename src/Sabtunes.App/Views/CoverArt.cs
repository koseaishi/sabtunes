using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using Sabtunes.App.Services;

namespace Sabtunes.App.Views;

/// <summary>
/// Attached properties that load a track's full-size album cover into an <see cref="Image"/>.
/// </summary>
public static class CoverArt
{
    /// <summary>The cover loader; set once on the window and inherited by every element below it.</summary>
    public static readonly DependencyProperty LoaderProperty = DependencyProperty.RegisterAttached(
        "Loader",
        typeof(CoverImageLoader),
        typeof(CoverArt),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits, OnLoadInputChanged));

    /// <summary>The path of the track whose album cover the Image shows.</summary>
    public static readonly DependencyProperty TrackPathProperty = DependencyProperty.RegisterAttached(
        "TrackPath",
        typeof(string),
        typeof(CoverArt),
        new PropertyMetadata(null, OnLoadInputChanged));

    /// <summary>
    /// Identifies the ClearWhileLoading attached property: when true, the previous cover is removed as soon as
    /// another one starts loading, so whatever lies beneath (a thumbnail of the new one) shows instead of a stale
    /// cover. Off where the cover rarely changes between loads, such as now playing within one album.
    /// </summary>
    public static readonly DependencyProperty ClearWhileLoadingProperty = DependencyProperty.RegisterAttached(
        "ClearWhileLoading", typeof(bool), typeof(CoverArt), new PropertyMetadata(false));

    public static bool GetClearWhileLoading(DependencyObject element) => (bool)element.GetValue(ClearWhileLoadingProperty);

    public static void SetClearWhileLoading(DependencyObject element, bool value) => element.SetValue(ClearWhileLoadingProperty, value);

    public static CoverImageLoader? GetLoader(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (CoverImageLoader?)element.GetValue(LoaderProperty);
    }

    public static void SetLoader(DependencyObject element, CoverImageLoader? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(LoaderProperty, value);
    }

    public static string? GetTrackPath(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (string?)element.GetValue(TrackPathProperty);
    }

    public static void SetTrackPath(DependencyObject element, string? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(TrackPathProperty, value);
    }

    // The images showing a cover, held weakly, so a cover chosen by hand shows at once.
    private static readonly ConditionalWeakTable<Image, object?> Shown = [];

    private static CoverImageLoader? _watched;

    private static void OnLoadInputChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        // The loader is inherited by every Image in the window; those without a track belong to someone else, such as
        // the album tiles, and clearing them here would remove their thumbnail.
        if (element is Image image && (e.Property == TrackPathProperty || GetTrackPath(image) is not null))
        {
            Shown.AddOrUpdate(image, null);
            Watch(GetLoader(image));
            ShowCover(image);
        }
    }

    private static void Watch(CoverImageLoader? loader)
    {
        if (loader is null || loader == _watched)
        {
            return;
        }

        if (_watched is not null)
        {
            _watched.CoversChanged -= OnCoversChanged;
        }

        _watched = loader;
        loader.CoversChanged += OnCoversChanged;
    }

    private static void OnCoversChanged(object? sender, EventArgs e)
    {
        foreach (var (image, _) in Shown)
        {
            if (image.Dispatcher.CheckAccess())
            {
                ShowCover(image);
            }
        }
    }

    // async void: runs from a WPF property-changed callback, which is event-like.
    private static async void ShowCover(Image image)
    {
        var trackPath = GetTrackPath(image);
        var loader = GetLoader(image);
        if (trackPath is null || loader is null)
        {
            image.Source = null;
            return;
        }

        if (loader.TryGetCached(trackPath, out var cached))
        {
            image.Source = cached;
            return;
        }

        if (GetClearWhileLoading(image))
        {
            image.Source = null;
        }

        try
        {
            var cover = await loader.LoadAsync(trackPath);

            // Tracks change faster than covers load when skipping; only the latest request may set the image.
            if (string.Equals(GetTrackPath(image), trackPath, StringComparison.Ordinal))
            {
                image.Source = cover;
            }
        }
        catch (Exception ex)
        {
            // Boundary of an async void: a broken cover must never take down the window.
            loader.ReportUnexpectedFailure(trackPath, ex);
        }
    }
}
