using System.Diagnostics.CodeAnalysis;
using ManagedBass;
using ManagedBass.Asio;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// Opens devices through BASS, BASSWASAPI or BASSASIO.
/// </summary>
internal sealed partial class BassOutputFactory : IAudioOutputFactory
{
    private const int WindowsDefault = -1;

    private readonly AsioDrivers _drivers;
    private readonly ILogger<BassOutputFactory> _logger;

    public BassOutputFactory(AsioDrivers drivers, ILogger<BassOutputFactory> logger)
    {
        _drivers = drivers;
        _logger = logger;
    }

    public bool TryOpen(
        OutputChoice choice,
        int sampleRate,
        [NotNullWhen(true)] out IAudioOutput? output,
        [NotNullWhen(false)] out OutputProblem? problem)
    {
        Errors error;
        output = choice.Kind switch
        {
            OutputKind.Exclusive => OpenExclusive(choice, sampleRate, out error),
            OutputKind.Asio => OpenAsio(choice, sampleRate, out error),
            _ => OpenShared(choice, out error),
        };
        if (output is null)
        {
            LogNotOpened(choice.Kind, choice.DeviceName, error);
            problem = new OutputProblem(Describe(error), choice.DeviceName);
            return false;
        }

        LogOpened(output.DeviceName, choice.Kind, output.SampleRate, output.BitsPerSample);
        problem = null;
        return true;
    }

    public void ReleaseDriver() => _drivers.Unload();

    private static OutputProblemKind Describe(Errors error) => error switch
    {

        // An ASIO driver whose device is not there does not load.
        Errors.Device or Errors.Driver => OutputProblemKind.NotConnected,
        Errors.Busy => OutputProblemKind.Busy,
        Errors.SampleFormat => OutputProblemKind.FormatRefused,
        Errors.NotAvailable => OutputProblemKind.ExclusiveRefused,
        _ => OutputProblemKind.Failed,
    };

    // BASS counts devices differently from BASSWASAPI, but knows their Windows ids.
    private static int? FindBassDevice(string id)
    {
        for (var i = 0; Bass.GetDeviceInfo(i, out var info); i++)
        {
            if (info.IsEnabled && info.Driver == id)
            {
                return i;
            }
        }

        return null;
    }

    private SharedOutput? OpenShared(OutputChoice choice, out Errors error)
    {
        if (WindowsDevices.Find(choice.DeviceId) is not { } device)
        {
            error = Errors.Device;
            return null;
        }

        var found = choice.DeviceId.Length == 0 ? WindowsDefault : FindBassDevice(device.Id);
        if (found is not { } number)
        {
            error = Errors.Device;
            return null;
        }

        return SharedOutput.TryOpen(choice, device, number, _logger, out error);
    }

    private PulledOutput? OpenExclusive(OutputChoice choice, int sampleRate, out Errors error)
    {
        error = Errors.Device;
        if (WindowsDevices.Find(choice.DeviceId) is not { } device)
        {
            return null;
        }

        int? ChooseRate(int wanted) => SampleRates.Choose(wanted, rate => WasapiDevice.Supports(device, rate));
        if (ChooseRate(sampleRate) is not { } rate)
        {
            error = Bass.LastError;
            return null;
        }

        var mixer = PulledOutput.CreateMixer(rate);
        if (WasapiDevice.TryOpen(device, mixer, _logger) is not { } opened)
        {
            error = Bass.LastError;
            Bass.StreamFree(mixer);
            return null;
        }

        return new PulledOutput(choice, opened, mixer, ChooseRate, _logger);
    }

    private PulledOutput? OpenAsio(OutputChoice choice, int sampleRate, out Errors error)
    {
        if (!_drivers.TryLoad(choice.DeviceId, out error))
        {
            return null;
        }

        static int? ChooseRate(int wanted) => SampleRates.Choose(wanted, AsioDevice.Supports);
        if (ChooseRate(sampleRate) is not { } rate)
        {
            error = Errors.SampleFormat;
            return null;
        }

        var mixer = PulledOutput.CreateMixer(rate);
        if (AsioDevice.TryOpen(_drivers, choice.DeviceName, choice.FirstChannel, mixer, rate, _logger) is not { } opened)
        {
            error = BassAsio.LastError;
            Bass.StreamFree(mixer);
            return null;
        }

        return new PulledOutput(choice, opened, mixer, ChooseRate, _logger);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Playing to {Device} ({Kind}) at {SampleRate} Hz, {Bits} bits")]
    private partial void LogOpened(string device, OutputKind kind, int sampleRate, int bits);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not open the output {Kind} {Device}: BASS error {Error}")]
    private partial void LogNotOpened(OutputKind kind, string device, Errors error);
}
