using System.Windows;
using System.Windows.Controls;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels;

namespace Sabtunes.App.Views;

/// <summary>
/// Attached properties that load an album thumbnail into an <see cref="Image"/>.
/// </summary>
/// <remarks>
/// Only the Image holds the bitmap, never a view model, so memory stays bounded by the loader's cache
/// however far the user scrolls. Recycled containers cancel their previous load.
/// </remarks>
public static class AlbumArt
{
    /// <summary>The thumbnail loader; set once on the window and inherited by every element below it.</summary>
    public static readonly DependencyProperty LoaderProperty = DependencyProperty.RegisterAttached(
        "Loader",
        typeof(ThumbnailImageLoader),
        typeof(AlbumArt),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits, OnLoadInputChanged));

    /// <summary>The thumbnail the Image shows.</summary>
    public static readonly DependencyProperty SourceProperty = DependencyProperty.RegisterAttached(
        "Source",
        typeof(ThumbnailReference),
        typeof(AlbumArt),
        new PropertyMetadata(null, OnLoadInputChanged));

    private static readonly DependencyProperty PendingLoadProperty = DependencyProperty.RegisterAttached(
        "PendingLoad",
        typeof(CancellationTokenSource),
        typeof(AlbumArt),
        new PropertyMetadata(null));

    public static ThumbnailImageLoader? GetLoader(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (ThumbnailImageLoader?)element.GetValue(LoaderProperty);
    }

    public static void SetLoader(DependencyObject element, ThumbnailImageLoader? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(LoaderProperty, value);
    }

    public static ThumbnailReference? GetSource(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (ThumbnailReference?)element.GetValue(SourceProperty);
    }

    public static void SetSource(DependencyObject element, ThumbnailReference? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(SourceProperty, value);
    }

    // Either input can arrive first when a container is realized, so both trigger a load.
    private static void OnLoadInputChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        // The loader is inherited by every Image in the window; those without a thumbnail belong to someone else.
        if (element is Image image && (e.Property == SourceProperty || GetSource(image) is not null))
        {
            ShowThumbnail(image);
        }
    }

    // async void: runs from a WPF property-changed callback, which is event-like.
    private static async void ShowThumbnail(Image image)
    {
        CancelPendingLoad(image);
        image.Source = null;

        var thumbnail = GetSource(image);
        var loader = GetLoader(image);
        if (thumbnail is null || loader is null)
        {
            return;
        }

        try
        {
            await LoadIntoAsync(image, thumbnail.Path, loader);
        }
        catch (Exception ex)
        {
            // Boundary of an async void: a broken thumbnail must never take down the window.
            loader.ReportUnexpectedFailure(thumbnail.Path, ex);
        }
    }

    private static async Task LoadIntoAsync(Image image, string thumbnailPath, ThumbnailImageLoader loader)
    {
        if (loader.TryGetCached(thumbnailPath, out var cached))
        {
            image.Source = cached;
            return;
        }

        using var cancellation = new CancellationTokenSource();
        image.SetValue(PendingLoadProperty, cancellation);

        var bitmap = await loader.LoadAsync(thumbnailPath, cancellation.Token);
        if (!cancellation.IsCancellationRequested)
        {
            image.Source = bitmap;
        }

        if (ReferenceEquals(image.GetValue(PendingLoadProperty), cancellation))
        {
            image.ClearValue(PendingLoadProperty);
        }
    }

    private static void CancelPendingLoad(Image image)
    {
        if (image.GetValue(PendingLoadProperty) is CancellationTokenSource pending)
        {
            pending.Cancel();
            image.ClearValue(PendingLoadProperty);
        }
    }
}
