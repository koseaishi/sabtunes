using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.App.ViewModels.Settings;

/// <summary>
/// The playback page: where the sound goes, and what may change it on the way.
/// </summary>
/// <remarks>Create on the UI thread: news about devices are brought there.</remarks>
public sealed partial class SoundOutputViewModel : ObservableObject
{
    private const int ChannelsPerPair = 2;

    // A device that is plugged in reports several times.
    private static readonly TimeSpan DeviceNewsDelay = TimeSpan.FromMilliseconds(500);

    private readonly SoundOutputService _sound;
    private readonly PlaybackService _playback;
    private readonly IOutputDevices _outputs;
    private readonly SynchronizationContext? _uiContext;
    private readonly ILogger<SoundOutputViewModel> _logger;

    // The way that is shown. ASIO is only used once a driver is picked.
    private OutputKind _kind;

    // Bumped per listing, so that an older one that took longer is dropped.
    private int _listVersion;

    // Bumped per news about devices, so that only the last of several counts.
    private int _newsVersion;

    [ObservableProperty]
    private IReadOnlyList<SettingChoice<OutputDevice>> _devices = [];

    [ObservableProperty]
    private IReadOnlyList<SettingChoice<int>> _channels = [];

    // Why the last choice could not be kept; empty while all is well.
    [ObservableProperty]
    private string _notice = "";

    /// <summary>Initializes a new instance of the <see cref="SoundOutputViewModel"/> class.</summary>
    /// <param name="sound">Holds the choices.</param>
    /// <param name="playback">Tells what plays.</param>
    /// <param name="outputs">Lists devices.</param>
    /// <param name="logger">The logger.</param>
    public SoundOutputViewModel(
        SoundOutputService sound, PlaybackService playback, IOutputDevices outputs, ILogger<SoundOutputViewModel> logger)
    {
        _sound = sound;
        _playback = playback;
        _outputs = outputs;
        _logger = logger;
        _uiContext = SynchronizationContext.Current;
        _kind = sound.Current.Output.Kind;
        Untouched = new PreferenceSwitch(
            () => _sound.Current.IsUntouched,
            () => ChangeAsync(_sound.ToggleUntouchedAsync))
        {
            Title = Phrase.Of("Untouched sound"),
            Description = Phrase.Of("Every sample reaches the device as it is in the file: no ReplayGain, and always at full volume. Turn your device or amplifier down first."),
        };

        _sound.Changed += (_, _) => ShowChoices();
        _playback.CurrentTrackChanged += (_, _) => ShowSignal();
        _playback.StateChanged += (_, _) => ShowSignal();
        _playback.Volume.Changed += (_, _) => ShowSignal();
        _outputs.Changed += OnDevicesChanged;
    }

    public IReadOnlyList<SettingChoice<OutputKind>> Ways { get; } =
    [
        new(OutputKind.Shared, SignalText.NameOf(OutputKind.Shared), Phrase.Of("Together with the sound of other apps. Windows mixes everything and converts it to one sample rate.")),
        new(OutputKind.Exclusive, SignalText.NameOf(OutputKind.Exclusive), Phrase.Of("The device plays only Sabtunes, at the sample rate of each song. Other apps are silent meanwhile, and the Windows volume does not count.")),
        new(OutputKind.Asio, SignalText.NameOf(OutputKind.Asio), Phrase.Of("Through the driver that came with your audio interface, past Windows. The Windows volume does not count.")),
    ];

    public IReadOnlyList<SettingChoice<ReplayGainMode>> Gains { get; } =
    [
        new(ReplayGainMode.Album, Phrase.Of("By album"), Phrase.Of("Albums are equally loud, and quiet songs within an album stay quiet.")),
        new(ReplayGainMode.Track, Phrase.Of("By song"), Phrase.Of("Every song is equally loud.")),
        new(ReplayGainMode.Off, Phrase.Of("Off"), Phrase.Of("Songs are as loud as in their files.")),
    ];

    /// <summary>Gets the switch for leaving the samples alone.</summary>
    public PreferenceSwitch Untouched { get; }

    public SettingChoice<OutputKind> Way => Ways.Single(way => way.Value == _kind);

    public SettingChoice<ReplayGainMode> Gain => Gains.Single(gain => gain.Value == _sound.Current.ReplayGain);

    public SettingChoice<OutputDevice>? Device =>
        IsWayUsed ? Devices.FirstOrDefault(device => device.Value.Id == _sound.Current.Output.DeviceId) : null;

    public SettingChoice<int>? ChannelPair => Channels.FirstOrDefault(pair => pair.Value == _sound.Current.Output.FirstChannel);

    public bool IsAsio => _kind == OutputKind.Asio;

    /// <summary>Gets a value indicating whether a driver is picked, so that it can show its settings.</summary>
    public bool HasDriver => IsAsio && IsWayUsed;

    public bool CanBeUntouched => _kind != OutputKind.Shared && IsWayUsed;

    public bool CanPickGain => !_sound.Current.IsUntouched;

    /// <summary>Gets what to do next when the way that is shown is not used yet.</summary>
    public string Hint =>
        !IsAsio || IsWayUsed ? ""
        : Devices.Count == 0 ? Phrase.Of("No ASIO driver is installed. It comes with the audio interface or from its maker's website.")
        : Phrase.Of("Pick the driver of your audio interface.");

    public string Problem => SignalText.Describe(_playback.OutputProblem);

    /// <summary>Gets the way from the file to the device, or an empty text when nothing plays.</summary>
    public string Signal =>
        _playback is { Signal: { } signal, CurrentTrack: { } track } ? SignalText.Describe(track.Path, signal) : "";

    /// <summary>Gets what changes the sound on that way.</summary>
    public string SignalChanges =>
        _playback.Signal is not { } signal ? Phrase.Of("Shown while a song plays.")
        : SignalText.DescribeChanges(signal, _playback.Volume.Applied) is { Length: > 0 } changes ? Phrase.With("On the way: {0}", changes)
        : Phrase.Of("Nothing changes the sound on the way.");

    private bool IsWayUsed => _sound.Current.Output.Kind == _kind;

    // When the page is shown: the devices as they are now.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RefreshAsync()
    {
        _kind = _sound.Current.Output.Kind;
        ShowChoices();
        return ListDevicesAsync();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task PickWayAsync(SettingChoice<OutputKind>? way)
    {
        if (way is null || way.Value == _kind)
        {
            return;
        }

        var used = _sound.Current.Output;
        _kind = way.Value;
        Channels = [];
        if (_kind == OutputKind.Asio)
        {
            await ListDevicesAsync();
            if (_kind == OutputKind.Asio && Devices.Count == 1)
            {
                await PickDeviceAsync(Devices[0]);
            }

            return;
        }

        // Windows and exclusive use know the same devices; an ASIO driver is none of them.
        await UseAsync(used.Kind == OutputKind.Asio ? new OutputChoice { Kind = _kind } : used with { Kind = _kind });
        await ListDevicesAsync();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task PickDeviceAsync(SettingChoice<OutputDevice>? device)
    {
        if (device is null || device == Device)
        {
            return;
        }

        await UseAsync(new OutputChoice
        {
            Kind = _kind,
            DeviceId = device.Value.Id,
            DeviceName = device.Value.Name,
        });
        await ListChannelsAsync(_listVersion);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task PickChannelsAsync(SettingChoice<int>? pair) =>
        pair is null || pair == ChannelPair || !HasDriver
            ? Task.CompletedTask
            : UseAsync(_sound.Current.Output with { FirstChannel = pair.Value });

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task PickGainAsync(SettingChoice<ReplayGainMode>? gain) =>
        gain is null || gain == Gain ? Task.CompletedTask : ChangeAsync(() => _sound.SetReplayGainAsync(gain.Value));

    // Some drivers only return once their window is closed.
    [RelayCommand]
    private async Task ShowDriverPanelAsync()
    {
        var driver = _sound.Current.Output;
        var isShown = await Task.Run(() => _outputs.TryShowDriverPanel(driver.DeviceId));
        Notice = isShown ? "" : Phrase.With("{0} has no settings to show.", driver.DeviceName);
    }

    [RelayCommand]
    private Task RetryAsync() => _playback.State == PlayerState.Stopped ? _playback.TogglePauseAsync() : Task.CompletedTask;

    private Task UseAsync(OutputChoice output) => ChangeAsync(() => _sound.UseOutputAsync(output));

    private async Task ChangeAsync(Func<Task> change)
    {
        try
        {
            Notice = "";
            await change();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Notice = Phrase.With("The settings could not be saved: {0}", ex.Message);
            LogNotSaved(ex);
        }

        // Also when nothing changed: the control on the page shows what was picked and may have to go back.
        ShowChoices();
    }

    private async Task ListDevicesAsync()
    {
        var version = ++_listVersion;
        var kind = _kind;
        var connected = await Task.Run(() => _outputs.GetDevices(kind));
        if (version != _listVersion)
        {
            return;
        }

        var devices = connected.Select(device => new SettingChoice<OutputDevice>(device, device.Name)).ToList();
        if (kind != OutputKind.Asio)
        {
            devices.Insert(0, new(new OutputDevice("", ""), Phrase.Of("The one Windows uses")));
        }

        var used = _sound.Current.Output;
        if (used.Kind == kind && devices.TrueForAll(device => device.Value.Id != used.DeviceId))
        {
            devices.Add(new(new OutputDevice(used.DeviceId, used.DeviceName), Phrase.With("{0} (not connected)", used.DeviceName)));
        }

        Devices = devices;
        ShowChoices();
        await ListChannelsAsync(version);
    }

    private async Task ListChannelsAsync(int version)
    {
        if (!HasDriver)
        {
            return;
        }

        var driver = _sound.Current.Output.DeviceId;
        var names = await Task.Run(() => _outputs.GetChannels(driver));
        if (version != _listVersion || !HasDriver || _sound.Current.Output.DeviceId != driver)
        {
            return;
        }

        Channels = Enumerable.Range(0, names.Count / ChannelsPerPair)
            .Select(pair => pair * ChannelsPerPair)
            .Select(first => new SettingChoice<int>(first, $"{first + 1} + {first + ChannelsPerPair}: {names[first]}, {names[first + 1]}"))
            .ToList();
        OnPropertyChanged(nameof(ChannelPair));
    }

    private void ShowChoices()
    {
        Untouched.Refresh();
        OnPropertyChanged(string.Empty);
    }

    private void ShowSignal()
    {
        OnPropertyChanged(nameof(Signal));
        OnPropertyChanged(nameof(SignalChanges));
        OnPropertyChanged(nameof(Problem));
    }

    // Raised on any thread.
    private void OnDevicesChanged(object? sender, EventArgs e) => _uiContext?.Post(_ => ShowDeviceNews(), null);

    // async void: called by an event handler; errors are logged.
    private async void ShowDeviceNews()
    {
        try
        {
            var version = ++_newsVersion;
            await Task.Delay(DeviceNewsDelay);
            if (version == _newsVersion)
            {
                await ListDevicesAsync();
            }
        }
        catch (Exception ex)
        {
            LogNotListed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not save the output")]
    private partial void LogNotSaved(Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not list the audio devices")]
    private partial void LogNotListed(Exception exception);
}
