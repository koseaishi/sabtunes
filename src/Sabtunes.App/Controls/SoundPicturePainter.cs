using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Sound;

namespace Sabtunes.App.Controls;

/// <summary>
/// Draws the whole song or a part of it, again and again into the same bitmap. Runs on every frame while a zoomed
/// picture moves along with the music.
/// </summary>
internal sealed class SoundPicturePainter
{
    // How many decibels below the brightest sound the picture turns dark. High sounds are weak, and the technical
    // picture is there to show them.
    private const double MusicalRange = 58;
    private const double TechnicalRange = 95;

    private const double DefaultDpi = 96;

    // Steps between two measured columns. Whole numbers, as this runs for every pixel.
    private const int BlendBits = 8;
    private const int BlendSteps = 1 << BlendBits;

    private readonly SpectrumPicture _picture;
    private readonly double _columnsPerSecond;
    private readonly int[] _pixelOf;
    private readonly int[] _strengths;
    private readonly int[] _pixels;
    private readonly int _width;

    private (double FirstPixel, double Seconds) _shown = (double.NaN, double.NaN);

    /// <summary>Prepares for a song.</summary>
    /// <param name="spectrum">Its frequencies.</param>
    /// <param name="kind">Musical or technical.</param>
    /// <param name="colors">The colours.</param>
    /// <param name="width">The width in pixels.</param>
    public SoundPicturePainter(AudioSpectrum spectrum, SoundPictureKind kind, SoundPictureColors colors, int width)
    {
        var isTechnical = kind == SoundPictureKind.Technical;
        _picture = isTechnical ? spectrum.Technical : spectrum.Musical;
        _columnsPerSecond = spectrum.ColumnsPerSecond;
        _pixelOf = SoundPalette.Spread(
            colors, _picture.Top, AudioSpectrum.ToSteps(isTechnical ? TechnicalRange : MusicalRange));
        _width = width;
        _strengths = new int[_picture.RowCount];
        _pixels = new int[width * _picture.RowCount];
        Bitmap = new WriteableBitmap(width, _picture.RowCount, DefaultDpi, DefaultDpi, PixelFormats.Pbgra32, null);
    }

    /// <summary>Gets the picture, one pixel high for each measured row.</summary>
    public WriteableBitmap Bitmap { get; }

    /// <summary>Gets the place of the drawn part's left edge, in pixels from the start of the song.</summary>
    public double FirstPixel => _shown.FirstPixel;

    /// <summary>Draws a part of the song, unless it is already there.</summary>
    /// <param name="start">Where the left edge is, in seconds.</param>
    /// <param name="seconds">How much fits into the width.</param>
    public void Paint(double start, double seconds)
    {
        // Moves by whole pixels, or fine lines would flicker on the way.
        var secondsPerPixel = seconds / _width;
        var firstPixel = secondsPerPixel > 0 ? Math.Round(start / secondsPerPixel) : 0;
        if (_shown == (firstPixel, seconds))
        {
            return;
        }

        _shown = (firstPixel, seconds);
        var columnsPerPixel = secondsPerPixel * _columnsPerSecond;
        var columns = _picture.Detail;

        // As long as the overview has a column for every pixel, it shows as much and takes less time.
        var overviewPerPixel = columnsPerPixel * _picture.Overview.Length / columns.Length;
        if (overviewPerPixel >= 1)
        {
            columnsPerPixel = overviewPerPixel;
            columns = _picture.Overview;
        }

        for (var x = 0; x < _width; x++)
        {
            ReadStrengths(columns, (firstPixel + x) * columnsPerPixel, columnsPerPixel);
            WriteColumn(x);
        }

        Bitmap.WritePixels(new Int32Rect(0, 0, _width, _picture.RowCount), _pixels, _width * sizeof(int), 0);
    }

    // Several columns on one pixel are averaged; between two columns, one turns into the other.
    private void ReadStrengths(ReadOnlySpan<byte> columns, double place, double columnsPerPixel)
    {
        var last = (columns.Length / _picture.RowCount) - 1;
        var from = Math.Clamp((int)place, 0, last);
        if (columnsPerPixel <= 1)
        {
            var blend = (int)(Math.Clamp(place - from, 0, 1) * BlendSteps);
            var here = ColumnAt(columns, from);
            var next = ColumnAt(columns, Math.Min(from + 1, last));
            for (var row = 0; row < _strengths.Length; row++)
            {
                _strengths[row] = ((here[row] * (BlendSteps - blend)) + (next[row] * blend)) >> BlendBits;
            }

            return;
        }

        var to = Math.Clamp((int)(place + columnsPerPixel), from + 1, last + 1);
        Array.Clear(_strengths);
        for (var column = from; column < to; column++)
        {
            var strengths = ColumnAt(columns, column);
            for (var row = 0; row < _strengths.Length; row++)
            {
                _strengths[row] += strengths[row];
            }
        }

        for (var row = 0; row < _strengths.Length; row++)
        {
            _strengths[row] /= to - from;
        }
    }

    private ReadOnlySpan<byte> ColumnAt(ReadOnlySpan<byte> columns, int column) =>
        columns.Slice(column * _picture.RowCount, _picture.RowCount);

    // Measured from the bottom up; bitmaps go from the top down.
    private void WriteColumn(int x)
    {
        var target = _pixels.Length - _width + x;
        foreach (var strength in _strengths)
        {
            _pixels[target] = _pixelOf[strength];
            target -= _width;
        }
    }
}
