namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Everything that is drawn of a song's sound.
/// </summary>
/// <param name="Waveform">How loud it is.</param>
/// <param name="Spectrum">How strong its frequencies are.</param>
public sealed record SoundGraph(Waveform Waveform, AudioSpectrum Spectrum);
