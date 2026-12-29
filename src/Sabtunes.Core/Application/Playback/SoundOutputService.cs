using Sabtunes.Core.Application.Settings;

namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// The user's choices about the output: the device, evening out loudness, and leaving the samples untouched.
/// </summary>
/// <remarks>Use it from the UI thread, like <see cref="PlaybackService"/>.</remarks>
public sealed class SoundOutputService
{
    private readonly PlaybackService _playback;
    private readonly UserSettingsService _settings;

    /// <summary>Initializes a new instance of the <see cref="SoundOutputService"/> class.</summary>
    /// <param name="playback">Plays to the output.</param>
    /// <param name="settings">Keeps the choices.</param>
    public SoundOutputService(PlaybackService playback, UserSettingsService settings)
    {
        _playback = playback;
        _settings = settings;
    }

    /// <summary>Raised when a choice was changed.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// Raised before the sound takes a way on which the volume set in Windows no longer lowers it, so it could be
    /// much louder than before.
    /// </summary>
    public event EventHandler? LoudnessRisked;

    /// <summary>Gets the choices.</summary>
    public SoundSettings Current { get; private set; } = new();

    /// <summary>Takes over the choices of the last session. The device is only opened once something plays.</summary>
    /// <param name="settings">The saved choices.</param>
    /// <returns>A task that completes once they apply.</returns>
    public Task RestoreAsync(SoundSettings settings) => ApplyAsync(settings);

    /// <summary>Plays to another output. A track that plays goes on there.</summary>
    /// <param name="output">Where to play.</param>
    /// <returns>A task that completes once the output is used and stored.</returns>
    public Task UseOutputAsync(OutputChoice output) => ChangeAsync(Current with { Output = output });

    /// <summary>Changes how loudness is evened out.</summary>
    /// <param name="mode">The new mode.</param>
    /// <returns>A task that completes once it is stored.</returns>
    public Task SetReplayGainAsync(ReplayGainMode mode) => ChangeAsync(Current with { ReplayGain = mode });

    /// <summary>
    /// Sends the samples to the device untouched, or lets the volume and ReplayGain change them again. They are at
    /// full volume then, so the music pauses first.
    /// </summary>
    /// <returns>A task that completes once it is stored.</returns>
    public Task ToggleUntouchedAsync() => ChangeAsync(Current with { WantsUntouched = !Current.WantsUntouched });

    private async Task ChangeAsync(SoundSettings changed)
    {
        var previous = Current;
        if (changed == previous)
        {
            return;
        }

        if (previous.Output.Kind == OutputKind.Shared && changed.Output.Kind != OutputKind.Shared)
        {
            LoudnessRisked?.Invoke(this, EventArgs.Empty);
        }

        // Another device at full volume can be as loud a surprise as untouched sound itself.
        if (changed.IsUntouched && (!previous.IsUntouched || changed.Output != previous.Output))
        {
            _playback.Pause();
        }

        var applying = ApplyAsync(changed);
        try
        {
            // Whatever counts by then, as a newer choice may be stored first.
            await Task.Run(() => _settings.Update(settings => settings with { Sound = Current })).ConfigureAwait(true);
        }
        finally
        {
            await applying.ConfigureAwait(true);
        }
    }

    private Task ApplyAsync(SoundSettings settings)
    {
        var isOtherOutput = settings.Output != Current.Output;
        Current = settings;
        _playback.SetReplayGain(settings.IsUntouched ? ReplayGainMode.Off : settings.ReplayGain);
        _playback.Volume.IsFixed = settings.IsUntouched;
        var applied = isOtherOutput ? _playback.ChangeOutputAsync(settings.Output) : Task.CompletedTask;
        Changed?.Invoke(this, EventArgs.Empty);
        return applied;
    }
}
