using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sabtunes.App.Controls;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.App;

/// <summary>
/// The lights behind the cover, and what they take from the cover and the audio picture.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class CoverLightsTests(WpfApplicationFixture wpf) : IDisposable
{
    private const int ColumnsPerSecond = 10;
    private const byte Loud = 220;

    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(100);

    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Colors_OfACover_AreItsStrongest_MostImportantFirst() => wpf.RunAsync(() =>
    {
        var colors = CoverColors.Find(CreateCover(Colors.Red, Colors.Red, Colors.Blue, Colors.Gray), 3);

        // Only two hues are there, so the first comes again.
        Assert.Equal([Colors.Red, Colors.Blue, Colors.Red], colors);
        return Task.CompletedTask;
    });

    [Fact]
    public void Colors_HiddenInWhatIsSeeThrough_DoNotCount()
    {
        var hidden = Color.FromArgb(0, 0, 0, byte.MaxValue);

        var colors = CoverColors.Find(CreateCover(hidden, hidden, Colors.Red, hidden), 3);

        Assert.All(colors, color => Assert.True(color.R > 200 && color.B < 40));
        Assert.Equal(Colors.Black, CoverColors.Find(CreateCover(hidden, hidden), 1)[0]);
    }

    [Fact]
    public Task Colors_OfABlackAndWhiteCover_AreGrey() => wpf.RunAsync(() =>
    {
        var color = CoverColors.Find(CreateCover(Colors.Black, Colors.White), 3)[0];

        Assert.Equal((color.R, color.R), (color.G, color.B));
        Assert.InRange(color.R, 100, 155);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(0, 0)]
    [InlineData(120, 1)]
    [InlineData(MusicalScale.RowCount - 1, 2)]
    public void Bands_OneSound_IsHeardInItsOwnBand(int row, int band)
    {
        var strengths = new double[SoundBands.Count];
        SoundBands.Read(CreateSpectrum(row), TimeSpan.FromSeconds(1.5), strengths);
        Assert.Equal(band, Array.IndexOf(strengths, strengths.Max()));
        Assert.True(strengths[band] > 0);

        // Nothing sounds in the first second, and reading past the end takes the last moment.
        SoundBands.Read(CreateSpectrum(row), TimeSpan.Zero, strengths);
        Assert.All(strengths, strength => Assert.Equal(0, strength));
        SoundBands.Read(CreateSpectrum(row), TimeSpan.FromHours(1), strengths);
        Assert.True(strengths[band] > 0);
    }

    [Fact]
    public Task Lights_FollowTheirPartOfTheSound_AndFadeWhenItStops() => wpf.RunAsync(() =>
    {
        var lights = new CoverLights
        {
            Spectrum = CreateSpectrum(0),
            PositionSource = () => TimeSpan.FromSeconds(1.5),
            Mood = SongMood.Energetic,
            IsActive = true,
        };

        lights.Advance(Step);
        Assert.True(lights.Strengths[0] > 0);
        Assert.Equal((0, 0), (lights.Strengths[1], lights.Strengths[2]));

        lights.IsActive = false;
        for (var i = 0; i < 30; i++)
        {
            lights.Advance(Step);
        }

        Assert.True(lights.Strengths[0] < 0.01);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Light_FirstColorIsThereAtOnce_AndTheNextFadesIn() => wpf.RunAsync(() =>
    {
        var light = new Light(0);

        light.ChangeColor(Colors.Red, isAtOnce: false);
        Assert.Equal(Colors.Red, light.Color);

        light.ChangeColor(Colors.Blue, isAtOnce: false);
        light.FadeToColor(Step);
        Assert.True(light.IsFading);
        Assert.True(light.Color is { R: > 0, B: > 0 });

        light.FadeToColor(TimeSpan.FromSeconds(10));
        Assert.Equal(Colors.Blue, light.Color);
        return Task.CompletedTask;
    });

    [Fact]
    public void Moods_MoveDifferently()
    {
        Assert.True(LightMotion.Of(SongMood.Energetic).Speed > LightMotion.Of(SongMood.Chill).Speed);
        Assert.All(Enum.GetValues<SongMood>(), mood => Assert.InRange(LightMotion.Of(mood).Glow, 0.1, 1));
        Assert.Equal(Enum.GetValues<SongMood>().Length, Enum.GetValues<SongMood>().Select(LightMotion.Of).Distinct().Count());
    }

    [Fact]
    public void Mood_Changes_WithoutAJump()
    {
        var (usual, dreamy) = (LightMotion.Of(SongMood.Any), LightMotion.Of(SongMood.Dreamy));

        Assert.InRange(usual.Towards(dreamy, 0.1).Reach, usual.Reach, usual.Reach + ((dreamy.Reach - usual.Reach) * 0.11));
        Assert.Equal(dreamy.Reach, usual.Towards(dreamy, 1).Reach, 6);
    }

    [Fact]
    public Task Mood_IsLookedUpWhenThePageOpens_AndForEachSongAfter() => _library.RunAsync(async (_, viewModel) =>
    {
        // Loud and driving songs, then quiet ones in a minor key.
        var tracks = _library.Get<ILibraryRepository>().GetAllTracks();
        _library.Get<ISongSoundRepository>().Save(tracks.Select((track, number) => new MeasuredSong(
            new SongFile(track.Path, new FileStamp(track.SizeBytes, track.ModifiedUtc)), new SongSound(-number, -number, -number, -number))).ToList());
        var lights = viewModel.Tools.Lights;
        var playback = _library.Get<PlaybackService>();
        await playback.PlayAsync([tracks[0], tracks[^2], tracks[1]], 0);
        await Task.Delay(500);
        Assert.Equal(SongMood.Any, lights.Mood);

        viewModel.Pages.NowPlaying.Open();
        await LibraryWindow.WaitUntilAsync(() => lights.Mood == SongMood.Energetic);

        // Skipped before its mood was there, the quiet song never shows.
        var moods = new List<SongMood>();
        lights.PropertyChanged += (_, _) => moods.Add(lights.Mood);
        await playback.NextAsync();
        await playback.NextAsync();
        await Task.Delay(800);
        Assert.All(moods, mood => Assert.Equal(SongMood.Energetic, mood));

        await playback.PreviousAsync();
        await LibraryWindow.WaitUntilAsync(() => lights.Mood == SongMood.Melancholic);
    });

    [Fact]
    public Task Button_TurnsTheLightsOffAndOn_AndTheyRestBehindOtherPages() => _library.RunAsync(async (window, viewModel) =>
    {
        await viewModel.Player.PlayAlbumCommand.ExecuteAsync(viewModel.Albums[0]);
        var page = window.NowPlayingPage;
        Assert.False(page.Lights.IsMoving);

        viewModel.Pages.NowPlaying.Open();
        OffScreen.Flush(window);
        Assert.Equal(SystemParameters.ClientAreaAnimation, page.Lights.IsMoving);

        page.LightsButton.Command.Execute(null);
        OffScreen.Flush(window);
        Assert.False(page.Lights.IsVisible);
        Assert.False(page.Lights.IsMoving);

        page.LightsButton.Command.Execute(null);
        OffScreen.Flush(window);
        Assert.True(page.Lights.IsVisible);

        viewModel.Pages.NowPlaying.Close();
        OffScreen.Flush(window);
        Assert.False(page.Lights.IsMoving);
    });

    // Upright stripes of equal width.
    private static BitmapSource CreateCover(params Color[] stripes)
    {
        const int StripeWidth = 80;
        const int BytesPerPixel = 4;

        var width = stripes.Length * StripeWidth;
        var pixels = new byte[width * width * BytesPerPixel];
        for (var i = 0; i < width * width; i++)
        {
            var color = stripes[i % width / StripeWidth];
            (pixels[i * BytesPerPixel], pixels[(i * BytesPerPixel) + 1], pixels[(i * BytesPerPixel) + 2]) = (color.B, color.G, color.R);
            pixels[(i * BytesPerPixel) + 3] = color.A;
        }

        return BitmapSource.Create(width, width, 96, 96, PixelFormats.Bgra32, null, pixels, width * BytesPerPixel);
    }

    // A second of silence, then one with a sound around one row.
    private static AudioSpectrum CreateSpectrum(int loudRow)
    {
        const int Seconds = 2;
        const int HalfWidth = 30;

        var musical = new byte[Seconds * ColumnsPerSecond * MusicalScale.RowCount];
        for (var i = ColumnsPerSecond * MusicalScale.RowCount; i < musical.Length; i++)
        {
            musical[i] = Math.Abs((i % MusicalScale.RowCount) - loudRow) <= HalfWidth ? Loud : (byte)0;
        }

        return AudioSpectrum.Create(44100, ColumnsPerSecond, musical, new byte[Seconds * ColumnsPerSecond * AudioSpectrum.TechnicalRowCount]);
    }
}
