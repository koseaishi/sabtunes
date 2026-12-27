using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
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
    }

    public void Dispose()
    {
        _playback.CurrentTrackChanged -= OnCurrentTrackChanged;
        _playback.TrackDetailsChanged -= OnCurrentTrackChanged;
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

    internal static IReadOnlyList<DetailRow> BuildDetails(Track track, AudioProperties? properties)
    {
        var rows = new List<DetailRow>();
        void Add(string label, string value)
        {
            if (value.Length > 0)
            {
                rows.Add(new DetailRow(label, value));
            }
        }

        Add("Album artist", track.AlbumArtist);
        Add("Year", track.Year > 0 ? track.Year.ToString(CultureInfo.InvariantCulture) : "");
        Add("Genre", track.Genre);
        Add("Track", FormatTrackNumber(track));
        Add("Length", TimeFormat.Format(track.Duration));
        Add("Format", FormatName(track.Path));
        if (properties is not null)
        {
            Add("Codec", properties.Codec);
            Add("Bitrate", FormatBitrate(properties.BitrateKbps));
            Add("Sample rate", FormatSampleRate(properties.SampleRateHz));
            Add("Bit depth", FormatBitDepth(properties.BitsPerSample));
            Add("Channels", FormatChannels(properties.Channels));
        }

        Add("File size", string.Create(CultureInfo.InvariantCulture, $"{track.SizeBytes / BytesPerMegabyte:0.0} MB"));
        Add("Track gain", FormatGain(track.ReplayGainTrackDb));
        Add("Album gain", FormatGain(track.ReplayGainAlbumDb));
        Add("Location", track.Path);
        return rows;
    }

    private static string FormatName(string path) =>
        Path.GetExtension(path).TrimStart('.').ToUpperInvariant();

    // Each returns "" for an unknown (0) value so the caller can skip it.
    private static string FormatSampleRate(int hertz) =>
        hertz > 0 ? string.Create(CultureInfo.InvariantCulture, $"{hertz / HertzPerKilohertz:0.###} kHz") : "";

    private static string FormatBitDepth(int bits) =>
        bits > 0 ? string.Create(CultureInfo.InvariantCulture, $"{bits}-bit") : "";

    private static string FormatBitrate(int kbps) =>
        kbps > 0 ? string.Create(CultureInfo.InvariantCulture, $"{kbps:N0} kbps") : "";

    private static string FormatTrackNumber(Track track)
    {
        if (track.TrackNumber <= 0)
        {
            return "";
        }

        return track.DiscNumber > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{track.TrackNumber} (disc {track.DiscNumber})")
            : track.TrackNumber.ToString(CultureInfo.InvariantCulture);
    }

    private static string FormatChannels(int channels) => channels switch
    {
        <= 0 => "",
        1 => "Mono",
        2 => "Stereo",
        _ => string.Create(CultureInfo.InvariantCulture, $"{channels} channels"),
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
        Details = BuildDetails(track, null);

        var properties = await Task.Run(() => _propertiesReader.TryRead(track.Path));
        if (version == _loadVersion)
        {
            Quality = FormatQuality(track.Path, properties);
            Details = BuildDetails(track, properties);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not show the now-playing details")]
    private partial void LogShowFailed(Exception exception);
}
