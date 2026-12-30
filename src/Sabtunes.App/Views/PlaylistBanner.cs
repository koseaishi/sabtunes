using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Artwork;

namespace Sabtunes.App.Views;

/// <summary>
/// The picture behind a playlist's name: a strip out of the spiral of its album covers, as wide as the page, or the
/// main colour of a picture the user chose.
/// </summary>
public sealed class PlaylistBanner : FrameworkElement
{
    /// <summary>Identifies the <see cref="Covers"/> property.</summary>
    public static readonly DependencyProperty CoversProperty = DependencyProperty.Register(
        nameof(Covers), typeof(IReadOnlyList<BannerCover>), typeof(PlaylistBanner), new PropertyMetadata(null, OnContentChanged));

    /// <summary>Identifies the <see cref="Picture"/> property.</summary>
    public static readonly DependencyProperty PictureProperty = DependencyProperty.Register(
        nameof(Picture), typeof(ThumbnailReference), typeof(PlaylistBanner), new PropertyMetadata(null, OnContentChanged));

    // Wider than a thumbnail is; those tiles get the full cover.
    private const double LargeTile = 200;

    private static readonly Duration FadeDuration = new(TimeSpan.FromMilliseconds(250));

    // One brush per cover, null while it is loading or when it cannot be read.
    private Brush?[] _tiles = [];
    private Brush? _color;

    // How many tiles, from the largest on, have the full cover or are getting it.
    private int _fullCovers;

    // Bumped per change, so images of a playlist the user already left never show.
    private int _version;

    public PlaylistBanner()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        Loaded += (_, _) => ShowContent();
    }

    /// <summary>Gets or sets the album covers, the largest first.</summary>
    public IReadOnlyList<BannerCover>? Covers
    {
        get => (IReadOnlyList<BannerCover>?)GetValue(CoversProperty);
        set => SetValue(CoversProperty, value);
    }

    /// <summary>Gets or sets the picture the user chose, which is used instead of the covers.</summary>
    public ThumbnailReference? Picture
    {
        get => (ThumbnailReference?)GetValue(PictureProperty);
        set => SetValue(PictureProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (_color is not null)
        {
            drawingContext.DrawRectangle(_color, null, new Rect(RenderSize));
        }
        else if (_tiles.Length > 0)
        {
            DrawSpiral(drawingContext, FibonacciSpiral.CreateWide(_tiles.Length));
        }
    }

    // As wide as the banner, or wider where the spiral would be too low for it, as with two covers in a narrow page.
    internal static double GetScale(FibonacciSpiral spiral, Size banner) =>
        Math.Max(banner.Width / spiral.Width, banner.Height / spiral.Height);

    // Tiles that grow past a thumbnail need the full cover.
    protected override async void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        try
        {
            if (_tiles.Length > 0 && Covers is { } covers)
            {
                await SharpenAsync(covers, _version);
            }
        }
        catch (Exception ex)
        {
            AlbumArt.GetLoader(this)?.ReportUnexpectedFailure("", ex);
        }
    }

    private void DrawSpiral(DrawingContext drawingContext, FibonacciSpiral spiral)
    {
        // The strip is where the spiral ends, with the most covers.
        var unit = GetScale(spiral, RenderSize);
        var left = ((spiral.Width * unit) - ActualWidth) / 2;
        var end = spiral.Tiles[^1];
        var middle = (end.Y + (end.Height / 2d)) * unit;
        var top = Math.Clamp(middle - (ActualHeight / 2), 0, Math.Max(0, (spiral.Height * unit) - ActualHeight));

        drawingContext.PushClip(new RectangleGeometry(new Rect(RenderSize)));
        for (var i = 0; i < _tiles.Length; i++)
        {
            if (_tiles[i] is { } cover)
            {
                // Whole pixels, or lines would show between the covers.
                var tile = spiral.Tiles[i];
                var corner = new Point(Math.Round((tile.X * unit) - left), Math.Round((tile.Y * unit) - top));
                var opposite = new Point(
                    Math.Round(((tile.X + tile.Width) * unit) - left),
                    Math.Round(((tile.Y + tile.Height) * unit) - top));
                drawingContext.DrawRectangle(cover, null, new Rect(corner, opposite));
            }
        }

        drawingContext.Pop();
    }

    private static void OnContentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((PlaylistBanner)d).ShowContent();

    // async void: runs from property and event handlers. A picture that cannot be shown is logged and left out.
    private async void ShowContent()
    {
        var version = ++_version;
        _tiles = [];
        _color = null;
        _fullCovers = 0;
        InvalidateVisual();
        if (AlbumArt.GetLoader(this) is not { } loader)
        {
            return;
        }

        try
        {
            if (Picture is { } picture)
            {
                await ShowColorAsync(picture.Path, version);
            }
            else if (Covers is { Count: > 0 } covers)
            {
                await ShowCoversAsync(covers, version);
            }
        }
        catch (Exception ex)
        {
            loader.ReportUnexpectedFailure(Picture?.Path ?? "", ex);
        }
    }

    private async Task ShowColorAsync(string path, int version)
    {
        var (image, isNew) = await LoadThumbnailAsync(path);
        if (version == _version && image is BitmapSource bitmap)
        {
            _color = FindColor(bitmap);
            Reveal(isNew);
        }
    }

    // Small covers first: they are there at once, and the full ones take their place without a visible change.
    private async Task ShowCoversAsync(IReadOnlyList<BannerCover> covers, int version)
    {
        var loaded = await Task.WhenAll(covers.Select(cover => LoadThumbnailAsync(cover.Thumbnail.Path)));
        if (version != _version)
        {
            return;
        }

        _tiles = loaded.Select(thumbnail => CreateBrush(thumbnail.Image)).ToArray();
        Reveal(Array.Exists(loaded, thumbnail => thumbnail.IsNew));

        await SharpenAsync(covers, version);
    }

    private async Task SharpenAsync(IReadOnlyList<BannerCover> covers, int version)
    {
        if (CoverArt.GetLoader(this) is not { } loader)
        {
            return;
        }

        var spiral = FibonacciSpiral.CreateWide(covers.Count);
        while (_fullCovers < covers.Count && spiral.Tiles[_fullCovers].Width * GetScale(spiral, RenderSize) > LargeTile)
        {
            var index = _fullCovers++;
            var path = covers[index].TrackPath;
            var cover = loader.TryGetCached(path, out var cached) ? cached : await loader.LoadAsync(path);
            if (version != _version)
            {
                return;
            }

            _tiles[index] = CreateBrush(cover) ?? _tiles[index];
            InvalidateVisual();
        }
    }

    private async Task<(ImageSource? Image, bool IsNew)> LoadThumbnailAsync(string path)
    {
        if (AlbumArt.GetLoader(this) is not { } loader)
        {
            return (null, false);
        }

        return loader.TryGetCached(path, out var cached) ? (cached, false) : (await loader.LoadAsync(path, CancellationToken.None), true);
    }

    // What was shown before is there at once; only something new fades in.
    private void Reveal(bool isNew)
    {
        InvalidateVisual();
        if (isNew && Motion.IsWanted(this))
        {
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, FadeDuration, FillBehavior.Stop));
        }
    }

    private static ImageBrush? CreateBrush(ImageSource? image)
    {
        if (image is null)
        {
            return null;
        }

        var brush = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        brush.Freeze();
        return brush;
    }

    private static SolidColorBrush FindColor(BitmapSource image)
    {
        // What is see-through counts as black, not as the colour hidden in it.
        var bitmap = new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);
        var stride = bitmap.PixelWidth * bitmap.Format.BitsPerPixel / 8;
        var pixels = new byte[stride * bitmap.PixelHeight];
        bitmap.CopyPixels(pixels, stride, 0);
        var found = ProminentColor.Find(pixels);
        var brush = new SolidColorBrush(Color.FromRgb(found.R, found.G, found.B));
        brush.Freeze();
        return brush;
    }
}
