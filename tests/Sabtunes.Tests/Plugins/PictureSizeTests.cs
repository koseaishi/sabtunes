using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sabtunes.Plugins.CoverSearch;

namespace Sabtunes.Tests.Plugins;

public sealed class PictureSizeTests
{
    [Fact]
    public void ReadJpeg_RealPicture_NeedsOnlyTheStart()
    {
        var picture = CreateJpeg(width: 640, height: 480);

        Assert.Equal(new PictureSize(640, 480), PictureSize.ReadJpeg(picture));
        Assert.Equal(new PictureSize(640, 480), PictureSize.ReadJpeg(picture.AsSpan(0, picture.Length / 2)));
    }

    [Fact]
    public void ReadJpeg_CutOffAnywhereOrNoPicture_NeverThrows()
    {
        var picture = CreateJpeg(width: 16, height: 16);
        for (var length = 0; length < picture.Length; length++)
        {
            var size = PictureSize.ReadJpeg(picture.AsSpan(0, length));
            Assert.True(size is null || size == new PictureSize(16, 16));
        }

        Assert.Null(PictureSize.ReadJpeg("<html>not a picture</html>"u8));
        Assert.Null(PictureSize.ReadJpeg([0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0, 0, 0, 0]));
    }

    private static byte[] CreateJpeg(int width, int height)
    {
        var encoder = new JpegBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(
            BitmapSource.Create(width, height, 96, 96, PixelFormats.Gray8, null, new byte[width * height], width)));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
