using System.Windows;
using System.Windows.Controls;
using Sabtunes.App.ViewModels;

namespace Sabtunes.App.Views;

/// <summary>
/// Shows the heart and stars of a song; the content template says how.
/// </summary>
public sealed class RatedSong : ContentControl
{
    /// <summary>Identifies the <see cref="Path"/> property.</summary>
    public static readonly DependencyProperty PathProperty = DependencyProperty.Register(
        nameof(Path), typeof(string), typeof(RatedSong), new PropertyMetadata(null, OnSongChanged));

    /// <summary>Identifies the <see cref="Ratings"/> property.</summary>
    public static readonly DependencyProperty RatingsProperty = DependencyProperty.Register(
        nameof(Ratings), typeof(SongRatingsViewModel), typeof(RatedSong), new PropertyMetadata(null, OnSongChanged));

    /// <summary>Identifies the <see cref="LeastRoom"/> property.</summary>
    public static readonly DependencyProperty LeastRoomProperty = DependencyProperty.Register(
        nameof(LeastRoom), typeof(double), typeof(RatedSong), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    // A default rather than a value set in the constructor, which a template could not change.
    static RatedSong() => ClipToBoundsProperty.OverrideMetadata(typeof(RatedSong), new FrameworkPropertyMetadata(true));

    public RatedSong()
    {
        Focusable = false;
    }

    /// <summary>Gets or sets the width it shares with a title. With less than this, the title gets all of it.</summary>
    public double LeastRoom
    {
        get => (double)GetValue(LeastRoomProperty);
        set => SetValue(LeastRoomProperty, value);
    }

    /// <summary>Gets or sets the song's file.</summary>
    public string? Path
    {
        get => (string?)GetValue(PathProperty);
        set => SetValue(PathProperty, value);
    }

    /// <summary>Gets or sets where ratings come from.</summary>
    public SongRatingsViewModel? Ratings
    {
        get => (SongRatingsViewModel?)GetValue(RatingsProperty);
        set => SetValue(RatingsProperty, value);
    }

    protected override Size MeasureOverride(Size constraint)
    {
        var size = base.MeasureOverride(constraint);
        return constraint.Width < LeastRoom ? new Size(0, size.Height) : size;
    }

    private static void OnSongChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var view = (RatedSong)d;
        view.Content = view is { Path: { } path, Ratings: { } ratings } ? ratings.For(path) : null;
    }
}
