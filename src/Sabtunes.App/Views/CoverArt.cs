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

    private static void OnLoadInputChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is Image image)
        {
            ShowCover(image);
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
