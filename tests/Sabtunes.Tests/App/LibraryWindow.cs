using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.Hosting;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels;
using Sabtunes.App.Views;
using Sabtunes.Core;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Infrastructure;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

/// <summary>
/// The real main window, off screen, on a small made-up library.
/// </summary>
internal sealed class LibraryWindow(WpfApplicationFixture wpf) : IDisposable
{
    public const string MusicFolder = @"C:\M";
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private readonly TemporaryDirectory _directory = new();
    private PlaylistService? _playlists;
    private IServiceProvider? _services;

    public FakeAudioFileSource Files { get; } = new();

    public FakeTagReader Tags { get; } = new();

    public GatedArtworkReader Artwork { get; } = new();

    public FakeAudioDecoder Decoder { get; } = new();

    public FakeAudioEngine Engine { get; } = new();

    public FakeOutputDevices Outputs { get; } = new();

    public FakeNameReader Names { get; } = new();

    public FakeSoundGraphStore SoundGraphs { get; } = new();

    public FakeMusicBeePlaylists MusicBee { get; } = new();

    public FakeHotkeyRegistrar Hotkeys { get; } = new();

    public OffScreenPluginWindows PluginWindows { get; } = new();

    public WeakReferenceMessenger Messenger { get; } = new();

    /// <summary>Gets or sets how many albums each artist has. Each artist is a group in the grid.</summary>
    public Dictionary<string, int> AlbumsByArtist { get; set; } = new() { ["Alpha"] = 30, ["Beta"] = 30, ["Gamma"] = 30 };

    /// <summary>Gets how many songs each album has.</summary>
    public int SongsPerAlbum { get; init; } = 1;

    /// <summary>Gets the year of an album by its number; by default it has none.</summary>
    public Func<int, int> YearOf { get; init; } = _ => 0;

    /// <summary>Gets where the plugins that come with the app are; by default there are none.</summary>
    public string? BuiltInPluginRoot { get; init; }

    /// <summary>Gets or sets what happens after the view model was made and before the window is.</summary>
    public Action<MainViewModel> BeforeWindow { get; set; } = _ => { };

    public string DataRoot => _directory.Path;

    /// <summary>Gets the playlists of the window that is open.</summary>
    public PlaylistService Playlists => _playlists ?? throw new InvalidOperationException("The window is not open.");

    public void Dispose()
    {
        Artwork.Dispose();
        _directory.Dispose();
    }

    /// <summary>Gets one of the open window's services.</summary>
    public T Get<T>()
        where T : notnull => (_services ?? throw new InvalidOperationException("The window is not open.")).GetRequiredService<T>();

    public static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The window did not get there in time.");
            await Task.Delay(10);
        }
    }

    public Task RunAsync(Func<MainWindow, MainViewModel, Task> body) => RunAsync(body, _ => { });

    /// <summary>Opens the window and runs a test on it.</summary>
    /// <param name="body">The test.</param>
    /// <param name="addFiles">Adds more songs to the library first.</param>
    public Task RunAsync(Func<MainWindow, MainViewModel, Task> body, Action<LibraryWindow> addFiles) => wpf.RunAsync(async () =>
    {
        addFiles(this);
        using var bindingErrors = BindingErrorListener.Attach();
        await using var services = BuildServices();
        _services = services;
        _playlists = services.GetRequiredService<PlaylistService>();
        var theme = wpf.Themes.Current;
        var viewModel = services.GetRequiredService<MainViewModel>();
        BeforeWindow(viewModel);
        var window = services.GetRequiredService<MainWindow>();
        OffScreen.Show(window);
        try
        {
            var albumCount = AlbumsByArtist.Values.Sum();
            await WaitUntilAsync(() => viewModel.Albums.Count == albumCount
                && viewModel.IsInitialized && !viewModel.IsScanning);
            OffScreen.Flush(window);
            await body(window, viewModel);
            OffScreen.Flush(window);
        }
        finally
        {
            window.Close();

            // Every window shares one theme: the next test must not find panels opened or resized by this one.
            wpf.Themes.Use(theme);
        }

        bindingErrors.AssertNone();
    });

    // The app's own wiring, without sound, files or Explorer. The window still registers with the Windows media
    // controls, as it does in the app.
    private ServiceProvider BuildServices()
    {
        AddLibrary();
        var paths = new StoragePaths(_directory.Path)
        {
            BuiltInPluginRoot = BuiltInPluginRoot ?? Path.Join(_directory.Path, "no-plugins"),
        };
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSabtunesCore();
        services.AddSabtunesInfrastructure(paths);
        services.AddSabtunesViews();
        services.AddSingleton<IMessenger>(Messenger);
        services.AddSingleton<IAudioEngine>(Engine);
        services.AddSingleton<IOutputDevices>(Outputs);
        services.AddSingleton<IAudioDecoder>(Decoder);
        services.AddSingleton<ISoundGraphStore>(SoundGraphs);
        services.AddSingleton<IMusicBeePlaylists>(MusicBee);
        services.AddSingleton<IAudioFileSource>(Files);
        services.AddSingleton<ITagReader>(Tags);
        services.AddSingleton<IArtworkReader>(Artwork);
        services.AddSingleton<IPluginWindows>(PluginWindows);
        services.AddSingleton<INameReader>(Names);
        services.AddSingleton<IShell>(new RecordingShell());
        services.AddSingleton<IHotkeyRegistrar>(Hotkeys);
        services.AddSingleton(wpf.Themes);

        var provider = services.BuildServiceProvider();
        provider.GetRequiredService<UserSettingsService>()
            .Update(settings => settings with { MusicFolders = [MusicFolder] });
        return provider;
    }

    private void AddLibrary()
    {
        foreach (var (artist, albumCount) in AlbumsByArtist)
        {
            for (var number = 1; number <= albumCount; number++)
            {
                AddAlbum(artist, number);
            }
        }
    }

    private void AddAlbum(string artist, int number)
    {
        for (var song = 1; song <= SongsPerAlbum; song++)
        {
            var file = Files.AddFile(MusicFolder, $@"{artist} {number:00}\{song}.flac");
            Tags.Tags[file.Path] = new TrackTags
            {
                Title = "Song",
                Artist = artist,
                AlbumArtist = artist,
                Album = $"Album {number:00}",
                TrackNumber = song,
                Year = YearOf(number),
            };
        }
    }

    /// <summary>Finds no covers, and holds the artwork pass while its gate is closed.</summary>
    internal sealed class GatedArtworkReader : IArtworkReader, IDisposable
    {
        private int _readCount;

        public ManualResetEventSlim Gate { get; } = new(initialState: true);

        public int ReadCount => _readCount;

        public byte[]? ReadCover(string trackPath)
        {
            Interlocked.Increment(ref _readCount);
            Gate.Wait(Timeout);
            return null;
        }

        public void Dispose() => Gate.Dispose();
    }
}
