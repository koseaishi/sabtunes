using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Sound;

namespace Sabtunes.App.Controls;

/// <summary>
/// The frequencies written beside an audio picture.
/// </summary>
internal static class FrequencyLabels
{
    /// <summary>The room they take on the left.</summary>
    public const double Width = 48;

    private const double Gap = 6;
    private const double TextSize = 11;

    private static readonly double[] Musical = [50, 100, 200, 500, 1000, 2000, 5000, 10000];
    private static readonly double[] Technical = [5000, 10000, 15000, 20000, 30000, 40000];

    /// <summary>Writes a frequency.</summary>
    /// <param name="hertz">The frequency.</param>
    /// <returns>The text.</returns>
    public static string Format(double hertz) => hertz >= 1000
        ? string.Create(CultureInfo.InvariantCulture, $"{hertz / 1000:0.#} kHz")
        : string.Create(CultureInfo.InvariantCulture, $"{hertz:0} Hz");

    /// <summary>Describes a place in a picture.</summary>
    /// <param name="time">The moment there.</param>
    /// <param name="kind">What the picture shows.</param>
    /// <param name="sampleRate">The samples per second of the song.</param>
    /// <param name="share">The height, from 0 at the bottom to 1 at the top.</param>
    /// <returns>The text; without a frequency above or below the picture.</returns>
    public static string Describe(string time, SoundPictureKind kind, int sampleRate, double share) =>
        share is < 0 or > 1 ? time : $"{time}  ·  {Format(FrequencyAt(kind, sampleRate, share))}";

    /// <summary>Gets the frequency at a height in a picture.</summary>
    /// <param name="kind">What the picture shows.</param>
    /// <param name="sampleRate">The samples per second of the song.</param>
    /// <param name="share">The height, from 0 at the bottom to 1 at the top.</param>
    /// <returns>The frequency.</returns>
    public static double FrequencyAt(SoundPictureKind kind, int sampleRate, double share) =>
        kind == SoundPictureKind.Technical ? share * sampleRate / 2 : MusicalScale.FrequencyAt(share);

    /// <summary>Draws the labels.</summary>
    /// <param name="drawingContext">Where to.</param>
    /// <param name="kind">What the picture shows.</param>
    /// <param name="sampleRate">The samples per second of the song.</param>
    /// <param name="height">The height of the picture.</param>
    /// <param name="look">The font, colour and scale.</param>
    public static void Draw(
        DrawingContext drawingContext, SoundPictureKind kind, int sampleRate, double height, LabelLook look)
    {
        var isTechnical = kind == SoundPictureKind.Technical;
        var typeface = new Typeface(look.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var free = double.PositiveInfinity;
        foreach (var frequency in isTechnical ? Technical : Musical)
        {
            var share = isTechnical ? frequency / (sampleRate / 2.0) : MusicalScale.ShareOf(frequency);
            var text = new FormattedText(
                Format(frequency),
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                typeface,
                TextSize,
                look.Brush,
                look.PixelScale);
            var top = ((1 - share) * height) - (text.Height / 2);

            // In a low picture some would touch the one below, or stick out at the top.
            if (top >= 0 && top + text.Height <= free)
            {
                drawingContext.DrawText(text, new Point(Width - Gap - text.Width, top));
                free = top;
            }
        }
    }

    /// <summary>How labels are written.</summary>
    /// <param name="Font">The font.</param>
    /// <param name="Brush">The colour.</param>
    /// <param name="PixelScale">How many pixels a unit of WPF is.</param>
    public readonly record struct LabelLook(FontFamily Font, Brush? Brush, double PixelScale);
}
