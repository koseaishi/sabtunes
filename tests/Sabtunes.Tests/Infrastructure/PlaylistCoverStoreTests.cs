using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Infrastructure;
using Sabtunes.Infrastructure.Artwork;

namespace Sabtunes.Tests.Infrastructure;

public sealed class PlaylistCoverStoreTests : IDisposable
{
    private const long PlaylistId = 7;

    private readonly TemporaryDirectory _directory = new();
    private readonly JpegThumbnailStore _thumbnails;
    private readonly PlaylistCoverStore _store;
    private readonly string _root;

    public PlaylistCoverStoreTests()
    {
        var paths = new StoragePaths(_directory.Path);
        _root = paths.PlaylistCoverRoot;
        _thumbnails = new JpegThumbnailStore(paths, NullLogger<JpegThumbnailStore>.Instance);
        _store = new PlaylistCoverStore(paths, _thumbnails, NullLogger<PlaylistCoverStore>.Instance);
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void GetOrCreate_NoAlbumHasACover_ReturnsNull() => Assert.Null(_store.GetOrCreate(PlaylistId, null, ["a", "b"]));

    [Fact]
    public void GetOrCreate_SameCoverOnSeveralAlbums_ShowsJustThatCover()
    {
        AddCover("a", Colors.Red);
        AddCover("b", Colors.Red);

        var picture = Read(_store.GetOrCreate(PlaylistId, null, ["a", "missing", "b"]));

        Assert.Equal(picture.PixelWidth, picture.PixelHeight);
        AssertColor(Colors.Red, picture, 0.5, 0.5);
    }

    [Fact]
    public void GetOrCreate_ThreeCovers_FillASquare_FirstOneIsTheLargest()
    {
        AddCover("a", Colors.Red);
        AddCover("wide", Colors.Lime, width: 400, height: 200);
        AddCover("tall", Colors.Blue, width: 200, height: 400);

        var picture = Read(_store.GetOrCreate(PlaylistId, null, ["a", "wide", "tall"]));

        Assert.Equal(picture.PixelWidth, picture.PixelHeight);
        AssertColor(Colors.Red, picture, 0.25, 0.9);
        AssertColor(Colors.Lime, picture, 0.75, 0.25);
        AssertColor(Colors.Blue, picture, 0.75, 0.75);
    }

    [Fact]
    public void GetOrCreate_SeeThroughCover_StaysSeeThrough()
    {
        AddCover("a", Color.FromArgb(0, 0, 0, byte.MaxValue));
        AddCover("b", Colors.Red);

        var picture = Read(_store.GetOrCreate(PlaylistId, null, ["a", "b"]));

        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, picture.PixelWidth * 4, 0);
        var solidity = pixels.Where((_, i) => i % 4 == 3).ToList();
        Assert.Contains((byte)0, solidity);
        Assert.Contains(byte.MaxValue, solidity);
    }

    [Fact]
    public void PickAlbums_SkipsMissingAndEqualCovers_AndStopsAtTheCount()
    {
        AddCover("a", Colors.Red);
        AddCover("same", Colors.Red);
        AddCover("b", Colors.Lime);
        AddCover("c", Colors.Blue);

        Assert.Equal(["a", "b"], _store.PickAlbums(["missing", "a", "same", "b", "c"], 2));
    }

    [Fact]
    public void GetOrCreate_CoverPastTheSeventh_ChangesNothing()
    {
        var keys = Enumerable.Range(0, 8).Select(number => $"album {number}").ToList();
        foreach (var (key, number) in keys.Select((key, number) => (key, number)))
        {
            AddCover(key, Color.FromRgb((byte)(number * 20), 100, 200));
        }

        Assert.Equal(_store.GetOrCreate(PlaylistId, null, keys.Take(7).ToList()), _store.GetOrCreate(PlaylistId, null, keys));
        Assert.NotEqual(_store.GetOrCreate(PlaylistId, null, keys.Take(6).ToList()), _store.GetOrCreate(PlaylistId, null, keys));
    }

    [Fact]
    public void GetOrCreate_OwnPicture_IsCutToItsMiddle_AndSongCoversReturnWhenItIsGone()
    {
        AddCover("a", Colors.Red);
        var own = Path.Join(_directory.Path, "own.png");
        File.WriteAllBytes(own, TestImages.CreatePng(Colors.Blue, width: 900, height: 300));

        var picture = Read(_store.GetOrCreate(PlaylistId, own, ["a"]));
        Assert.Equal(picture.PixelWidth, picture.PixelHeight);
        AssertColor(Colors.Blue, picture, 0.5, 0.5);

        File.Delete(own);
        AssertColor(Colors.Red, Read(_store.GetOrCreate(PlaylistId, own, ["a"])), 0.5, 0.5);
    }

    // Where the picture's stored top left, top right, bottom left and bottom right belong, by EXIF.
    [Theory]
    [InlineData(1, "RGBY")]
    [InlineData(2, "GRYB")]
    [InlineData(3, "YBGR")]
    [InlineData(4, "BYRG")]
    [InlineData(5, "RBGY")]
    [InlineData(6, "BRYG")]
    [InlineData(7, "YGBR")]
    [InlineData(8, "GYRB")]
    public void GetOrCreate_PhotoFromAPhone_IsTurnedTheRightWayUp(ushort orientation, string expected)
    {
        var colors = new Dictionary<char, Color> { ['R'] = Colors.Red, ['G'] = Colors.Lime, ['B'] = Colors.Blue, ['Y'] = Colors.Yellow };
        var photo = Path.Join(_directory.Path, "photo.jpg");
        File.WriteAllBytes(photo, TestImages.CreatePhoto([Colors.Red, Colors.Lime, Colors.Blue, Colors.Yellow], orientation));

        var picture = Read(_store.GetOrCreate(PlaylistId, photo, []));

        AssertColor(colors[expected[0]], picture, 0.25, 0.25);
        AssertColor(colors[expected[1]], picture, 0.75, 0.25);
        AssertColor(colors[expected[2]], picture, 0.25, 0.75);
        AssertColor(colors[expected[3]], picture, 0.75, 0.75);
    }

    [Fact]
    public void GetOrCreate_NothingChanged_KeepsTheFile_AndAChangeReplacesIt()
    {
        AddCover("a", Colors.Red);
        AddCover("b", Colors.Blue);
        var first = _store.GetOrCreate(PlaylistId, null, ["a", "b"])!;
        var drawn = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(first, drawn);

        Assert.Equal(first, _store.GetOrCreate(PlaylistId, null, ["a", "b"]));
        Assert.Equal(drawn, File.GetLastWriteTimeUtc(first));

        var second = _store.GetOrCreate(PlaylistId, null, ["b", "a"]);
        Assert.NotEqual(first, second);
        Assert.Equal(second, Assert.Single(Directory.GetFiles(_root)));
    }

    [Fact]
    public void GetOrCreate_OldFileStillOpen_ReturnsTheNewCover()
    {
        AddCover("a", Colors.Red);
        AddCover("b", Colors.Blue);
        var first = _store.GetOrCreate(PlaylistId, null, ["a", "b"])!;
        using var reader = new FileStream(first, FileMode.Open, FileAccess.Read, FileShare.Read);

        var second = _store.GetOrCreate(PlaylistId, null, ["b", "a"]);

        Assert.NotEqual(first, second);
        Assert.True(File.Exists(second));
    }

    [Fact]
    public void GetOrCreate_OneCoverBroken_UsesTheOthers()
    {
        AddCover("a", Colors.Red);
        AddCover("b", Colors.Blue);
        File.WriteAllBytes(_thumbnails.GetThumbnailPath("a"), [1, 2, 3]);

        var picture = Read(_store.GetOrCreate(PlaylistId, null, ["a", "b"]));

        AssertColor(Colors.Blue, picture, 0.5, 0.5);
        Assert.Equal(picture.PixelWidth, picture.PixelHeight);
    }

    [Fact]
    public void Delete_LeavesTheCoversOfOtherPlaylists()
    {
        AddCover("a", Colors.Red);
        _store.GetOrCreate(PlaylistId, null, ["a"]);
        var other = _store.GetOrCreate(77, null, ["a"]);

        _store.Delete(PlaylistId);

        Assert.Equal(other, Assert.Single(Directory.GetFiles(_root)));
    }

    private void AddCover(string albumKey, Color color, int width = 300, int height = 300) =>
        _thumbnails.Save(albumKey, TestImages.CreatePng(color, width, height));

    private static BitmapFrame Read(string? path) =>
        BitmapFrame.Create(new Uri(path!), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

    private static void AssertColor(Color expected, BitmapSource picture, double x, double y)
    {
        var pixel = new byte[4];
        var place = new Int32Rect((int)(picture.PixelWidth * x), (int)(picture.PixelHeight * y), 1, 1);
        new FormatConvertedBitmap(picture, PixelFormats.Bgr32, null, 0).CopyPixels(place, pixel, 4, 0);
        Assert.InRange(pixel[0], expected.B - 12, expected.B + 12);
        Assert.InRange(pixel[1], expected.G - 12, expected.G + 12);
        Assert.InRange(pixel[2], expected.R - 12, expected.R + 12);
    }
}
