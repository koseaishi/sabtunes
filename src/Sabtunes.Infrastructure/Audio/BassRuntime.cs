using ManagedBass;
using Microsoft.Extensions.Logging;

namespace Sabtunes.Infrastructure.Audio;

/// <summary>
/// Starts BASS and loads its format plugins, so that files can be decoded; ends it when the app closes. Decoding runs on
/// BASS's silent "no sound" device, so it goes on whatever happens to the devices that play.
/// </summary>
internal sealed partial class BassRuntime : IDisposable
{
    /// <summary>The device that decodes and never plays.</summary>
    public const int NoSoundDevice = 0;

    /// <summary>The rate asked for where the device decides itself.</summary>
    public const int DefaultSampleRate = 44100;

    private static readonly string[] PluginFileNames =
        ["bassflac.dll", "bassopus.dll", "bassape.dll", "basswv.dll", "bassalac.dll"];

    private readonly ILogger<BassRuntime> _logger;

    public BassRuntime(ILogger<BassRuntime> logger)
    {
        _logger = logger;
        if (!Bass.Init(NoSoundDevice, DefaultSampleRate, DeviceInitFlags.Default, IntPtr.Zero, IntPtr.Zero)
            && Bass.LastError != Errors.Already)
        {
            LogNotStarted(Bass.LastError);
        }

        LoadPlugins();
    }

    /// <summary>
    /// Has this thread create streams on the silent device. BASS remembers a device per thread, and frees the
    /// streams of a device together with it.
    /// </summary>
    public static void UseForDecoding() => Bass.CurrentDevice = NoSoundDevice;

    public void Dispose()
    {
        UseForDecoding();
        Bass.Free();
    }

    private void LoadPlugins()
    {
        foreach (var fileName in PluginFileNames)
        {
            var path = Path.Join(AppContext.BaseDirectory, fileName);
            if (File.Exists(path) && Bass.PluginLoad(path) == 0 && Bass.LastError != Errors.Already)
            {
                LogPluginFailed(fileName, Bass.LastError);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "BASS did not start: error {Error}")]
    private partial void LogNotStarted(Errors error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not load BASS plugin {FileName}: {Error}")]
    private partial void LogPluginFailed(string fileName, Errors error);
}
