using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sabtunes.App.Controls;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Playback;
using static Sabtunes.Tests.Fakes.FakeAudioDecoder;

namespace Sabtunes.Tests.App;

/// <summary>The wave on the seek bar and the audio picture, in the real main window.</summary>
[Collection(WpfApplicationTests.Name)]
public sealed class SoundPictureWindowTests(WpfApplicationFixture wpf) : IDisposable
{
    private const string First = @"C:\M\Alpha 01\1.flac";
    private const string Second = @"C:\M\Alpha 02\1.flac";
    private const string Unreadable = @"C:\M\Alpha 03\1.flac";

    private static readonly string[] QueueShares = ["15", "49", "85"];

    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task SeekStyle_PickedInTheMenu_ChangesTheBarAndIsChecked() => RunAsync(async (window, sound) =>
    {
        var wave = OffScreen.Descendants<SeekWave>(window.SeekBar).Single();
        Assert.True(wave.IsVisible);
        await PlayAsync(First);
        await LibraryWindow.WaitUntilAsync(() => wave.Waveform is not null);

        Pick(sound.SeekStyles, "Solid wave");
        OffScreen.Flush(window);
        Assert.Equal(SeekStyle.Solid, wave.WaveStyle);
        Assert.Equal("Solid wave", Assert.Single(sound.SeekStyles, style => style.IsSelected).Label);

        Pick(sound.SeekStyles, "Line");
        OffScreen.Flush(window);
        Assert.False(wave.IsVisible);
    });

    [Fact]
    public Task Wave_IsNotTallerThanThePlayButton_SoTheBarKeepsItsHeight() => RunAsync((window, sound) =>
    {
        var bar = window.SoundPictureButton;
        Pick(sound.SeekStyles, "Line");
        OffScreen.Flush(window);
        var before = window.AlbumGrid.ActualHeight;

        Pick(sound.SeekStyles, "Bars");
        OffScreen.Flush(window);

        Assert.True(bar.IsVisible);
        Assert.Equal(before, window.AlbumGrid.ActualHeight);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Picture_OpensAboveTheBar_WithTheSongMeasuredBefore() => RunAsync(async (window, sound) =>
    {
        await PlayAsync(First);
        await LibraryWindow.WaitUntilAsync(() => sound.Waveform is not null);
        Assert.False(window.SoundPicturePanel.IsVisible);
        Assert.NotNull(sound.Spectrum);
        Assert.True(_library.SoundGraphs.Contains(First));

        sound.TogglePictureCommand.Execute(null);
        Assert.True(window.PictureSlide.IsMoving);
        await LibraryWindow.WaitUntilAsync(() => !window.PictureSlide.IsMoving);
        OffScreen.Flush(window);

        Assert.True(window.SoundPicturePanel.IsVisible);
        Assert.Equal("", sound.PictureStatus);
        var panelBottom = window.SoundPicturePanel.TranslatePoint(new Point(0, window.SoundPicturePanel.ActualHeight), window).Y;
        Assert.True(panelBottom <= window.SeekBar.TranslatePoint(default, window).Y);
        Assert.True(window.SoundPicturePanel.ActualWidth > window.AlbumGrid.ActualWidth);
    });

    [Theory]
    [InlineData(1000, 220)]
    [InlineData(700, 220)]
    [InlineData(700, 480)]
    public Task Picture_OnlyTakesRoomFromTheQueue(double windowHeight, double wantedHeight) => RunAsync(async (window, sound) =>
    {
        window.Height = windowHeight;
        sound.ResizePicture(wantedHeight);
        await PlayAsync(First);
        OffScreen.Flush(window);
        var cover = (FrameworkElement)VisualTreeHelper.GetChild(window.NowPlayingHero, 0);
        var (coverSize, queueHeight) = (cover.ActualHeight, window.QueuePanel.ActualHeight);
        var gridHeight = window.AlbumGrid.ActualHeight;

        sound.TogglePictureCommand.Execute(null);

        // Nothing below it moves while it slides over.
        OffScreen.Flush(window);
        Assert.Equal((coverSize, queueHeight), (cover.ActualHeight, window.QueuePanel.ActualHeight));
        Assert.Equal(gridHeight, window.AlbumGrid.ActualHeight);

        await LibraryWindow.WaitUntilAsync(() => !window.PictureSlide.IsMoving);
        OffScreen.Flush(window);
        var pictureHeight = window.SoundPicturePanel.ActualHeight;
        Assert.Equal(coverSize, cover.ActualHeight);
        Assert.Equal(queueHeight - pictureHeight, window.QueuePanel.ActualHeight, 1);
        Assert.Equal(gridHeight - pictureHeight, window.AlbumGrid.ActualHeight, 1);

        sound.TogglePictureCommand.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => !window.PictureSlide.IsMoving);
        OffScreen.Flush(window);
        Assert.False(window.SoundPicturePanel.IsVisible);
        Assert.Equal((coverSize, queueHeight), (cover.ActualHeight, window.QueuePanel.ActualHeight));
    });

    [Fact]
    public Task Cover_KeepsItsSize_WhenTheWindowGetsLowerWithThePictureOpen() => RunAsync(async (window, sound) =>
    {
        window.Height = 1000;
        await PlayAsync(First);
        var cover = (FrameworkElement)VisualTreeHelper.GetChild(window.NowPlayingHero, 0);
        window.Height = 700;
        OffScreen.Flush(window);
        var closedSize = cover.ActualHeight;
        window.Height = 1000;
        sound.ResizePicture(400);
        sound.TogglePictureCommand.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => !window.PictureSlide.IsMoving);

        window.Height = 700;
        OffScreen.Flush(window);

        Assert.Equal(closedSize, cover.ActualHeight, 1);
        Assert.InRange(window.SoundPicturePanel.ActualHeight, 120, 399);
    });

    // The picture's height depends on the room of the queue, and that on the picture: the layout must come to an end.
    [Fact]
    public Task Layout_ComesToRest_AtAnySize() => RunAsync(async (window, sound) =>
    {
        await PlayAsync(First);
        sound.ResizePicture(480);
        sound.TogglePictureCommand.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => !window.PictureSlide.IsMoving);
        var themes = _library.Get<ThemeService>();
        foreach (var queueShare in QueueShares)
        {
            themes.Set(ThemeKeys.QueueShare, queueShare);
            for (var height = 500.3; height < 1200; height += 73.7)
            {
                window.Height = height;
                OffScreen.Flush(window);
                Assert.InRange(window.SoundPicturePanel.ActualHeight, 120, 480);
            }

            themes.Set(ThemeKeys.ShowRightPanel, bool.FalseString);
            OffScreen.Flush(window);
            Assert.Equal(480, window.SoundPicturePanel.ActualHeight);
            themes.Set(ThemeKeys.ShowRightPanel, bool.TrueString);
            OffScreen.Flush(window);
        }
    });

    [Fact]
    public Task Picture_ZoomedElsewhereWhilePaused_StaysThere() => RunAsync(async (window, sound) =>
    {
        sound.TogglePictureCommand.Execute(null);
        await PlayAsync(First);
        await LibraryWindow.WaitUntilAsync(() => sound.Spectrum is not null && window.SeekBar.Maximum > 1);
        var player = _library.Get<PlayerViewModel>();
        player.PlayPauseCommand.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => !window.PictureSlide.IsMoving);
        OffScreen.Flush(window);
        var picture = OffScreen.Descendants<SoundPicture>(window.SoundPicturePanel).Single();

        picture.LookAt(moment: picture.Maximum, factor: 0.1);
        await Task.Delay(300);
        Assert.Equal(picture.Maximum * 0.9, picture.SecondsAt(0), 0.01);

        player.PlayPauseCommand.Execute(null);
        await Task.Delay(300);
        Assert.Equal(picture.Maximum * 0.9, picture.SecondsAt(0), 0.01);
    });

    [Fact]
    public Task Picture_ClosedWhileStillOpening_EndsClosed() => RunAsync(async (window, sound) =>
    {
        sound.TogglePictureCommand.Execute(null);
        await Task.Delay(60);
        sound.TogglePictureCommand.Execute(null);

        await LibraryWindow.WaitUntilAsync(() => !window.PictureSlide.IsMoving);
        Assert.False(window.SoundPicturePanel.IsVisible);
    });

    [Fact]
    public Task Line_GlidesToASeek_InsteadOfJumping() => RunAsync(async (window, sound) =>
    {
        sound.TogglePictureCommand.Execute(null);
        await PlayAsync(First);
        await LibraryWindow.WaitUntilAsync(() => sound.Spectrum is not null && window.SeekBar.Maximum > 1);
        _library.Get<PlayerViewModel>().PlayPauseCommand.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => !window.PictureSlide.IsMoving);
        OffScreen.Flush(window);
        var picture = OffScreen.Descendants<SoundPicture>(window.SoundPicturePanel).Single();
        await LibraryWindow.WaitUntilAsync(() => !picture.IsFollowing);
        var before = picture.MarkerPlace;

        var half = TimeSpan.FromSeconds(picture.Maximum / 2);
        ((Fakes.FakeAudioEngine)_library.Get<IAudioEngine>()).Position = half;
        Seek(half);
        Assert.Equal(before, picture.MarkerPlace, 1);
        Assert.True(picture.IsFollowing);

        await LibraryWindow.WaitUntilAsync(() => !picture.IsFollowing);
        Assert.Equal(half.TotalSeconds, picture.SecondsAt(picture.MarkerPlace), 0.5);
    });

    [Fact]
    public Task AnotherSong_ReplacesBoth_AndGoingBackDoesNotReadTheFileAgain() => RunAsync(async (_, sound) =>
    {
        sound.TogglePictureCommand.Execute(null);
        await PlayAsync(First);
        await LibraryWindow.WaitUntilAsync(() => sound.Waveform is not null && sound.Spectrum is not null);
        var (waveform, spectrum) = (sound.Waveform, sound.Spectrum);

        await PlayAnotherAsync(sound, Second);
        Assert.NotSame(waveform, sound.Waveform);
        var opened = _library.Decoder.OpenCount;

        await PlayAnotherAsync(sound, First);
        Assert.Same(waveform, sound.Waveform);
        Assert.Same(spectrum, sound.Spectrum);
        Assert.Equal(opened, _library.Decoder.OpenCount);
    });

    [Fact]
    public Task SongThatCannotBeRead_SaysSo() => RunAsync(async (_, sound) =>
    {
        sound.TogglePictureCommand.Execute(null);
        Assert.Equal("Nothing is playing", sound.PictureStatus);

        await PlayAsync(Unreadable);

        await LibraryWindow.WaitUntilAsync(() => sound.PictureStatus == "This song could not be read");
        Assert.Null(sound.Spectrum);
    });

    [Theory]
    [InlineData("Musical")]
    [InlineData("Technical")]
    public Task Picture_EveryKind_DrawsAndKnowsWhichMomentIsWhere(string kind) => RunAsync(async (window, sound) =>
    {
        sound.TogglePictureCommand.Execute(null);
        Pick(sound.PictureKinds, kind);
        Pick(sound.PictureColors, "Blue");
        await PlayAsync(First);
        await LibraryWindow.WaitUntilAsync(() => sound.Spectrum is not null);
        await LibraryWindow.WaitUntilAsync(() => window.SeekBar.Maximum > 1);
        OffScreen.Flush(window);

        var picture = OffScreen.Descendants<SoundPicture>(window.SoundPicturePanel).Single();
        Assert.Equal(SoundPictureColors.Blue, picture.Colors);
        Assert.True(picture.IsFollowing);
        Assert.Equal(0, picture.SecondsAt(picture.MarkerPlace), 0.01);
        Assert.Equal(picture.Maximum, picture.SecondsAt(picture.ActualWidth), 0.01);
    });

    [Fact]
    public Task KnownSong_TakesThePlaceOfTheLastOne_WithoutAGap() => RunAsync(async (window, sound) =>
    {
        await OpenPictureAsync(window, sound);
        await PlayAnotherAsync(sound, Second);
        var hadGap = false;
        sound.PropertyChanged += (_, _) => hadGap |= sound.Spectrum is null || sound.Waveform is null || sound.PictureStatus.Length > 0;

        await PlayAnotherAsync(sound, First);

        Assert.False(hadGap);
    });

    [Fact]
    public Task Picture_StaysAsItIs_WhileAnotherSongLoads() => RunAsync(async (window, sound) =>
    {
        var picture = await OpenPictureAsync(window, sound);
        Assert.False(picture.IsWaiting);
        picture.LookAt(moment: picture.Maximum, factor: 0.1);
        await Task.Delay(100);
        var before = picture.FirstShownPixel;

        picture.SetCurrentValue(SoundPicture.IsWaitingProperty, true);
        picture.SetCurrentValue(SoundPicture.MaximumProperty, picture.Maximum / 2);
        await Task.Delay(100);
        Assert.Equal(before, picture.FirstShownPixel);

        picture.SetCurrentValue(SoundPicture.IsWaitingProperty, false);
        await LibraryWindow.WaitUntilAsync(() => picture.FirstShownPixel != before);
    });

    [Fact]
    public Task SongThatTakesLong_DoesNotLeaveTheLastOneThere() => RunAsync(async (window, sound) =>
    {
        using var gate = new ManualResetEventSlim();
        _library.Decoder.Songs[Second] = new FakeSong(2, _ =>
        {
            gate.Wait(TimeSpan.FromSeconds(10));
            return (1, 1);
        });
        await OpenPictureAsync(window, sound);

        await PlayAsync(Second);
        await LibraryWindow.WaitUntilAsync(() => sound.Spectrum is null && sound.Waveform is null);
        Assert.NotEmpty(sound.PictureStatus);

        gate.Set();
        await LibraryWindow.WaitUntilAsync(() => sound.Spectrum is not null);
    });

    [Fact]
    public Task Background_IsThereBeforeTheSong() => RunAsync(async (window, sound) =>
    {
        sound.TogglePictureCommand.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => !window.PictureSlide.IsMoving);
        OffScreen.Flush(window);
        var picture = OffScreen.Descendants<SoundPicture>(window.SoundPicturePanel).Single();
        Assert.Null(sound.Spectrum);

        var bitmap = new RenderTargetBitmap((int)picture.ActualWidth, (int)picture.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var copy = new DrawingVisual();
        using (var context = copy.RenderOpen())
        {
            context.DrawRectangle(new VisualBrush(picture) { Stretch = Stretch.None }, null, new Rect(picture.RenderSize));
        }

        bitmap.Render(copy);
        var pixel = new int[1];
        bitmap.CopyPixels(new Int32Rect(bitmap.PixelWidth - 20, 20, 1, 1), pixel, sizeof(int), 0);
        Assert.Equal(SoundPalette.Get(picture.Colors)[0], pixel[0]);
    });

    [Fact]
    public Task Sound_AppearsSlowly_OnlyTheFirstTime() => RunAsync(async (window, sound) =>
    {
        var picture = await OpenPictureAsync(window, sound);
        var wave = OffScreen.Descendants<SeekWave>(window.SeekBar).Single();

        await PlayAnotherAsync(sound, Second);
        Assert.Equal((true, true), (picture.IsAppearing, wave.IsAppearing));

        // Kept from before, and the last one is still on its way.
        await PlayAnotherAsync(sound, First);
        Assert.Equal((false, false), (picture.IsAppearing, wave.IsAppearing));
    });

    [Fact]
    public Task Picture_StopsAskingForFrames_WhenClosed() => RunAsync(async (window, sound) =>
    {
        sound.TogglePictureCommand.Execute(null);
        await PlayAsync(First);
        await LibraryWindow.WaitUntilAsync(() => sound.Spectrum is not null);
        OffScreen.Flush(window);
        var picture = OffScreen.Descendants<SoundPicture>(window.SoundPicturePanel).Single();
        Assert.True(picture.IsFollowing);

        sound.TogglePictureCommand.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => !window.PictureSlide.IsMoving);
        OffScreen.Flush(window);

        Assert.False(picture.IsFollowing);
    });

    [Fact]
    public Task DraggingInThePicture_MovesTheSeekBarAlong_AndSeeksOnRelease() => RunAsync(async (window, sound) =>
    {
        var picture = await OpenPictureAsync(window, sound);
        var engine = (Fakes.FakeAudioEngine)_library.Get<IAudioEngine>();
        var before = engine.LastSeek;
        var middle = picture.ActualWidth / 2;

        picture.BeginDrag(middle);
        Assert.Equal(picture.SecondsAt(middle), window.SeekBar.Value, 0.001);
        Assert.True(window.SeekBar.IsHeld);

        // Longer than the player's own updates take: they must not pull it back.
        picture.DragTo(middle + 50);
        await Task.Delay(500);
        Assert.Equal(picture.SecondsAt(middle + 50), window.SeekBar.Value, 0.001);
        Assert.Equal(window.SeekBar.Value, window.SeekBar.ShownValue, 0.001);
        Assert.Equal(before, engine.LastSeek);

        picture.DragTo(picture.ActualWidth);
        RaiseLeftButton(picture, UIElement.MouseLeftButtonUpEvent);
        Assert.Equal(engine.Duration - TimeSpan.FromSeconds(1), engine.LastSeek);
        Assert.False(window.SeekBar.IsHeld);
    });

    [Fact]
    public Task SeekBarDrag_GoesOnWithItsKnob_AndEndsWhenInterrupted() => RunAsync(async (window, _) =>
    {
        await PlayAsync(First);
        OffScreen.Flush(window);
        window.SeekBar.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
        {
            RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent,
        });
        Assert.True(window.SeekBar.IsHeld);

        Mouse.Capture(OffScreen.Descendants<System.Windows.Controls.Primitives.Thumb>(window.SeekBar).First());
        Assert.True(window.SeekBar.IsHeld);

        Mouse.Capture(null);
        Assert.False(window.SeekBar.IsHeld);
    });

    [Fact]
    public Task DragInterrupted_PutsBothBackWhereTheSongIs() => RunAsync(async (window, sound) =>
    {
        var picture = await OpenPictureAsync(window, sound);
        var engine = (Fakes.FakeAudioEngine)_library.Get<IAudioEngine>();
        var before = engine.LastSeek;
        RaiseLeftButton(picture, UIElement.MouseLeftButtonDownEvent);
        picture.DragTo(picture.ActualWidth / 2);

        picture.ReleaseMouseCapture();

        Assert.Equal(before, engine.LastSeek);
        Assert.False(window.SeekBar.IsHeld);
        Assert.Equal(engine.Position.TotalSeconds, window.SeekBar.Value, 0.5);
    });

    [Fact]
    public Task SongChangedWhileMeasuring_OnlyShowsTheNewOne() => RunAsync(async (_, sound) =>
    {
        using var gate = new ManualResetEventSlim();
        _library.Decoder.Songs[First] = new FakeSong(2, _ =>
        {
            gate.Wait(TimeSpan.FromSeconds(10));
            return (1, 1);
        });
        sound.TogglePictureCommand.Execute(null);
        await PlayAsync(First);
        await LibraryWindow.WaitUntilAsync(() => _library.Decoder.OpenCount == 1);

        await PlayAsync(Second);
        await LibraryWindow.WaitUntilAsync(() => sound.Waveform is not null && sound.Spectrum is not null);
        var (waveform, spectrum) = (sound.Waveform, sound.Spectrum);
        gate.Set();
        await Task.Delay(300);

        Assert.Same(waveform, sound.Waveform);
        Assert.Same(spectrum, sound.Spectrum);
    });

    [Fact]
    public Task MeasuringFails_SaysSo() => RunAsync(async (_, sound) =>
    {
        _library.Decoder.Songs[First] = new FakeSong(2, _ => throw new InvalidOperationException("Broken on purpose"));
        sound.TogglePictureCommand.Execute(null);

        await PlayAsync(First);

        await LibraryWindow.WaitUntilAsync(() => sound.PictureStatus == "This song could not be read");
    });

    [Fact]
    public Task SongChangedWhileDragging_DropsTheDrag() => RunAsync(async (window, sound) =>
    {
        sound.TogglePictureCommand.Execute(null);
        await PlayAsync(First);
        await LibraryWindow.WaitUntilAsync(() => sound.Spectrum is not null && window.SeekBar.Maximum > 1);
        OffScreen.Flush(window);
        var picture = OffScreen.Descendants<SoundPicture>(window.SoundPicturePanel).Single();
        RaiseLeftButton(picture, UIElement.MouseLeftButtonDownEvent);
        Assert.True(picture.IsMouseCaptured);

        await PlayAnotherAsync(sound, Second);
        var engine = (Fakes.FakeAudioEngine)_library.Get<IAudioEngine>();
        var before = engine.LastSeek;
        Assert.False(picture.IsMouseCaptured);
        Assert.False(window.SeekBar.IsHeld);
        RaiseLeftButton(picture, UIElement.MouseLeftButtonUpEvent);

        Assert.Equal(before, engine.LastSeek);
    });

    [Fact]
    public Task Wheel_ZoomsIn_UntilAnotherSongPlays() => RunAsync(async (window, sound) =>
    {
        sound.TogglePictureCommand.Execute(null);
        await PlayAsync(First);
        await LibraryWindow.WaitUntilAsync(() => sound.Spectrum is not null && window.SeekBar.Maximum > 1);
        OffScreen.Flush(window);
        var picture = OffScreen.Descendants<SoundPicture>(window.SoundPicturePanel).Single();
        double ShownSeconds() => picture.SecondsAt(picture.ActualWidth) - picture.SecondsAt(0);

        picture.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, Mouse.MouseWheelDeltaForOneLine)
        {
            RoutedEvent = UIElement.MouseWheelEvent,
        });
        Assert.Equal(picture.Maximum / 1.25, ShownSeconds(), 0.01);

        await PlayAnotherAsync(sound, Second);
        Assert.Equal(picture.Maximum, ShownSeconds(), 0.01);
    });

    [Fact]
    public Task Picture_Reopened_ShowsWhereTheSongIsNow() => RunAsync(async (window, sound) =>
    {
        sound.TogglePictureCommand.Execute(null);
        await PlayAsync(First);
        await LibraryWindow.WaitUntilAsync(() => sound.Spectrum is not null && window.SeekBar.Maximum > 1);
        _library.Get<PlayerViewModel>().PlayPauseCommand.Execute(null);
        OffScreen.Flush(window);
        var picture = OffScreen.Descendants<SoundPicture>(window.SoundPicturePanel).Single();
        for (var i = 0; i < 10; i++)
        {
            picture.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, Mouse.MouseWheelDeltaForOneLine)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
            });
        }

        sound.TogglePictureCommand.Execute(null);
        await LibraryWindow.WaitUntilAsync(() => !window.PictureSlide.IsMoving);
        OffScreen.Flush(window);
        var before = picture.FirstShownPixel;

        // The zoom went to wherever the real pointer is, so go to the other half of the song.
        var share = picture.SecondsAt(0) < picture.Maximum / 2 ? 0.9 : 0.1;
        var position = TimeSpan.FromSeconds(picture.Maximum * share);
        ((Fakes.FakeAudioEngine)_library.Get<IAudioEngine>()).Position = position;
        Seek(position);
        OffScreen.Flush(window);
        Assert.Equal(before, picture.FirstShownPixel);

        sound.TogglePictureCommand.Execute(null);
        OffScreen.Flush(window);
        Assert.NotEqual(before, picture.FirstShownPixel);
    });

    private static void RaiseLeftButton(UIElement target, RoutedEvent routedEvent) =>
        target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routedEvent });

    private async Task<SoundPicture> OpenPictureAsync(MainWindow window, SoundViewModel sound)
    {
        sound.TogglePictureCommand.Execute(null);
        await PlayAsync(First);
        await LibraryWindow.WaitUntilAsync(() =>
            sound.Spectrum is not null && window.SeekBar.Maximum > 1 && !window.PictureSlide.IsMoving);
        OffScreen.Flush(window);
        return OffScreen.Descendants<SoundPicture>(window.SoundPicturePanel).Single();
    }

    private void Seek(TimeSpan position)
    {
        var player = _library.Get<PlayerViewModel>();
        player.BeginSeek();
        player.PositionSeconds = position.TotalSeconds;
        player.CommitSeek();
    }

    private static void Pick(IReadOnlyList<PickableOption> options, string label) =>
        options.Single(option => option.Label == label).PickCommand.Execute(null);

    // The last song stays until the next one is ready.
    private async Task PlayAnotherAsync(SoundViewModel sound, string path)
    {
        var last = sound.Spectrum;
        await PlayAsync(path);
        await LibraryWindow.WaitUntilAsync(() => sound.Spectrum is not null && sound.Spectrum != last);
    }

    private Task PlayAsync(string path) => _library.Get<PlaybackService>().PlayAsync([TestTracks.Create(path)], 0);

    private Task RunAsync(Func<MainWindow, SoundViewModel, Task> body)
    {
        _library.Decoder.Songs[First] = FakeSong.Tone(2, 440);
        _library.Decoder.Songs[Second] = FakeSong.Tone(2, 880);
        return _library.RunAsync((window, viewModel) => body(window, viewModel.Player.Sound));
    }
}
