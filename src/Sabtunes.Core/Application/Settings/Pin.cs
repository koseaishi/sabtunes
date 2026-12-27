namespace Sabtunes.Core.Application.Settings;

/// <summary>
/// An album or a playlist the user keeps in the top bar.
/// </summary>
/// <param name="Kind">What it is.</param>
/// <param name="Key">The album's key, or the playlist's database id.</param>
public sealed record Pin(PinKind Kind, string Key);
