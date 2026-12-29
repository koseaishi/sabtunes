namespace Sabtunes.Core.Application.Playback;

/// <summary>
/// The way the sound takes to the device.
/// </summary>
public enum OutputKind
{
    /// <summary>Through the Windows mixer, together with every other app.</summary>
    Shared,

    /// <summary>Straight to the device, which no other app can use meanwhile (exclusive WASAPI).</summary>
    Exclusive,

    /// <summary>Through the ASIO driver of an audio interface.</summary>
    Asio,
}
