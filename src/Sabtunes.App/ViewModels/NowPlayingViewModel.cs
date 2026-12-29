using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The now-playing panel: the current track's cover, tags and technical details.
/// </summary>
public sealed partial class NowPlayingViewModel : ObservableObject, IDisposable
{
    private const double BytesPerMegabyte = 1024 * 1024;
    private const double HertzPerKilohertz = 1000;

    private readonly PlaybackService _playback;
    private readonly IAudioPropertiesReader _propertiesReader;
    private readonly ILogger<NowPlayingViewModel> _logger;

    // Bumped per track, so properties read for a track the user already skipped past are dropped.
    private int _loadVersion;

    // Of the track that is shown, once read.
    private AudioProperties? _properties;
    private string _output = "";

    [ObservableProperty]
    private bool _hasTrack;

    [ObservableProperty]
    private string? _trackPath;

    /// <summary>Whether the whole cover is shown instead of a square cut from it.</summary>
    [ObservableProperty]
    private bool _isFullCoverShown;

    [ObservableProperty]
    private string _title = "";

    [ObservableProperty]
    private string _artist = "";

    [ObservableProperty]
    private string _album = "";

    [ObservableProperty]
    private string? _albumKey;

    [ObservableProperty]
    private string _quality = "";

    [ObservableProperty]
    private IReadOnlyList<DetailRow> _details = [];

    public NowPlayingViewModel(
        PlaybackService playback,
        IAudioPropertiesReader propertiesReader,
        ILogger<NowPlayingViewModel> logger)
    {
        _playback = playback;
        _propertiesReader = propertiesReader;
        _logger = logger;
        _playback.CurrentTrackChanged += OnCurrentTrackChanged;
        _playback.TrackDetailsChanged += OnCurrentTrackChanged;
        _playback.StateChanged += OnSignalChanged;
        _playback.Volume.Changed += OnSignalChanged;
    }

    public void Dispose()
    {
        _playback.CurrentTrackChanged -= OnCurrentTrackChanged;
        _playback.TrackDetailsChanged -= OnCurrentTrackChanged;
        _playback.StateChanged -= OnSignalChanged;
        _playback.Volume.Changed -= OnSignalChanged;
    }

    internal static string FormatQuality(string path, AudioProperties? properties)
    {
        var parts = new List<string> { FormatName(path) };
        if (properties is not null)
        {
            parts.Add(FormatBitDepth(properties.BitsPerSample));
            parts.Add(FormatSampleRate(properties.SampleRateHz));
            parts.Add(FormatBitrate(properties.BitrateKbps));
        }

        return string.Join(" · ", parts.Where(part => part.Length > 0));
    }

    internal static IReadOnlyList<DetailRow> BuildDetails(Track track, AudioProperties? properties, string output = "")
    {
        var rows = new List<DetailRow>();
        void Add(string label, string value)
        {
            if (value.Length > 0)
            {
                rows.Add(new DetailRow(label, value));
            }
        }

        Add(Phrase.Of("Album artist"), track.AlbumArtist);
        Add(Phrase.Of("Year"), track.Year > 0 ? track.Year.ToString(CultureInfo.InvariantCulture) : "");
        Add(Phrase.Of("Genre"), track.Genre);
        Add(Phrase.Of("Track"), FormatTrackNumber(track));
        Add(Phrase.Of("Length"), TimeFormat.Format(track.Duration));
        Add(Phrase.Of("Format"), FormatName(track.Path));
        if (properties is not null)
        {
            Add(Phrase.Of("Codec"), properties.Codec);
            Add(Phrase.Of("Bitrate"), FormatBitrate(properties.BitrateKbps));
            Add(Phrase.Of("Sample rate"), FormatSampleRate(properties.SampleRateHz));
            Add(Phrase.Of("Bit depth"), FormatBitDepth(properties.BitsPerSample));
            Add(Phrase.Of("Channels"), FormatChannels(properties.Channels));
        }

        Add(Phrase.Of("Output"), output);
        Add(Phrase.Of("File size"), string.Create(CultureInfo.InvariantCulture, $"{track.SizeBytes / BytesPerMegabyte:0.0} MB"));
        Add(Phrase.Of("Track gain"), FormatGain(track.ReplayGainTrackDb));
        Add(Phrase.Of("Album gain"), FormatGain(track.ReplayGainAlbumDb));
        Add(Phrase.Of("Location"), track.Path);
        return rows;
    }

    private static string FormatName(string path) =>
        Path.GetExtension(path).TrimStart('.').ToUpperInvariant();

    // Each returns "" for an unknown (0) value so the caller can skip it.
    private static string FormatSampleRate(int hertz) =>
        hertz > 0 ? string.Create(CultureInfo.InvariantCulture, $"{hertz / HertzPerKilohertz:0.###} kHz") : "";

    private static string FormatBitDepth(int bits) =>
        bits > 0 ? Phrase.With("{0}-bit", bits) : "";

    private static string FormatBitrate(int kbps) =>
        kbps > 0 ? string.Create(CultureInfo.InvariantCulture, $"{kbps:N0} kbps") : "";

    private static string FormatTrackNumber(Track track)
    {
        if (track.TrackNumber <= 0)
        {
            return "";
        }

        return track.DiscNumber > 0
            ? Phrase.With("{0} (disc {1})", track.TrackNumber, track.DiscNumber)
            : track.TrackNumber.ToString(CultureInfo.InvariantCulture);
    }

    private static string FormatChannels(int channels) => channels switch
    {
        <= 0 => "",
        1 => Phrase.Of("Mono"),
        2 => Phrase.Of("Stereo"),
        _ => Phrase.With("{0} channels", channels),
    };

    private static string FormatGain(double? gainDb) =>
        gainDb is { } gain ? string.Create(CultureInfo.InvariantCulture, $"{gain:+0.00;-0.00;0.00} dB") : "";

    // async void: event handler. The properties read is best-effort; failures are logged.
    private async void OnCurrentTrackChanged(object? sender, EventArgs e)
    {
        try
        {
            await ShowAsync(_playback.CurrentTrack);
        }
        catch (Exception ex)
        {
            LogShowFailed(ex);
        }
    }

    // The volume changes many times while it is dragged, but seldom what there is to say about it.
    private void OnSignalChanged(object? sender, EventArgs e)
    {
        var output = DescribeOutput();
        if (_playback is { CurrentTrack: { } track, Signal: not null } && output != _output)
        {
            _output = output;
            Details = BuildDetails(track, _properties, output);
        }
    }

    private string DescribeOutput()
    {
        if (_playback.Signal is not { } signal)
        {
            return "";
        }

        var changes = SignalText.DescribeChanges(signal, _playback.Volume.Applied);
        return changes.Length == 0 ? SignalText.DescribeOutput(signal) : $"{SignalText.DescribeOutput(signal)} ({changes})";
    }

    private async Task ShowAsync(Track? track)
    {
        var version = ++_loadVersion;
        if (!string.Equals(AlbumKey, track?.AlbumKey, StringComparison.Ordinal))
        {
            IsFullCoverShown = false;
        }

        AlbumKey = track?.AlbumKey;
        HasTrack = track is not null;
        TrackPath = track?.Path;
        if (track is null)
        {
            Details = [];
            return;
        }

        Title = track.Title;
        Artist = track.Artist;
        Album = track.Album;

        // Tags are known already; show them now and fill in the stream details once read.
        Quality = FormatQuality(track.Path, null);
        _properties = null;
        _output = DescribeOutput();
        Details = BuildDetails(track, null, _output);

        var properties = await Task.Run(() => _propertiesReader.TryRead(track.Path));
        if (version == _loadVersion)
        {
            _properties = properties;
            Quality = FormatQuality(track.Path, properties);
            Details = BuildDetails(track, properties, _output);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not show the now-playing details")]
    private partial void LogShowFailed(Exception exception);
}
