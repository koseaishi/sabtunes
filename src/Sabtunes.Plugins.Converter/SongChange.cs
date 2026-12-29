namespace Sabtunes.Plugins.Converter;

/// <summary>
/// News about a song, on its way from the converting threads to the window.
/// </summary>
/// <param name="Row">The song.</param>
/// <param name="State">How far it is now.</param>
/// <param name="Text">The same in words.</param>
/// <param name="Command">The FFmpeg command it is converted with, once that is known.</param>
internal sealed record SongChange(SongRowViewModel Row, SongState State, string Text, string? Command = null);
