namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// How the user wants music to sound: the device, and what may change the samples on their way to it.
/// </summary>
public sealed record SoundSettings
{
    /// <summary>Gets where the sound goes.</summary>
    public OutputChoice Output { get; init; } = new();

    /// <summary>Gets how loudness is evened out.</summary>
    public ReplayGainMode ReplayGain { get; init; } = ReplayGainMode.Album;

    /// <summary>Gets a value indicating whether the samples should reach the device untouched where that is possible.</summary>
    public bool WantsUntouched { get; init; }

    /// <summary>Gets a value indicating whether samples are left alone. Windows never does that when it mixes.</summary>
    public bool IsUntouched => WantsUntouched && Output.Kind != OutputKind.Shared;
}
