using ManagedBass;
using ManagedBass.Asio;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// Loads ASIO drivers, one at a time. A driver stays loaded between songs, as some take seconds to load, and while its
/// own settings window is open.
/// </summary>
internal sealed partial class AsioDrivers : IDisposable
{
    private readonly object _gate = new();
    private readonly ILogger<AsioDrivers> _logger;

    // BASSASIO holds a raw pointer to the callback; keeping it in a field stops the GC from collecting it.
    private readonly AsioNotifyProcedure _onNotify;

    private string _loaded = "";

    // Unloading a driver while its settings window is open could crash it, so that waits.
    private bool _isPanelOpen;
    private bool _isUnloadDue;

    public AsioDrivers(ILogger<AsioDrivers> logger)
    {
        _logger = logger;
        _onNotify = (_, _) => Changed?.Invoke();

        // Only possible before the drivers are first asked for, and only once; it throws after that.
        try
        {
            BassAsio.Unicode = true;
        }
        catch (BassException ex)
        {
            LogNamesInCodePage(ex.ErrorCode);
        }
    }

    /// <summary>Raised on a thread of the driver when it was changed, for example in its settings window.</summary>
    public event Action? Changed;

    /// <summary>Lists the installed drivers. Their names are what tells them apart: two can share one file.</summary>
    /// <returns>The drivers, whether or not their device is connected.</returns>
    public static IReadOnlyList<OutputDevice> GetAll()
    {
        var drivers = new List<OutputDevice>();
        for (var i = 0; BassAsio.GetDeviceInfo(i, out var info); i++)
        {
            drivers.Add(new OutputDevice(info.Name, info.Name));
        }

        return drivers;
    }

    /// <summary>Loads a driver and unloads the one before.</summary>
    /// <param name="id">The driver.</param>
    /// <param name="error">Why it failed.</param>
    /// <returns><see langword="false"/> on failure, which is logged.</returns>
    public bool TryLoad(string id, out Errors error)
    {
        lock (_gate)
        {
            error = Errors.OK;
            if (_loaded.Length > 0 && _loaded == id)
            {
                return true;
            }

            if (_isPanelOpen)
            {
                error = Errors.Busy;
                LogNotLoaded(id, error);
                return false;
            }

            Unload();
            var index = GetAll().ToList().FindIndex(driver => driver.Id == id);

            // A thread of its own, as a driver belongs to the thread it is loaded on and ours come and go.
            if (index < 0 || !BassAsio.Init(index, AsioInitFlags.Thread))
            {
                error = index < 0 ? Errors.Device : BassAsio.LastError;
                LogNotLoaded(id, error);
                return false;
            }

            BassAsio.SetNotify(_onNotify, IntPtr.Zero);
            _loaded = id;
            return true;
        }
    }

    /// <summary>Gets the names of a driver's output channels.</summary>
    /// <param name="id">The driver.</param>
    /// <returns>The names; empty when it does not load.</returns>
    public IReadOnlyList<string> GetChannels(string id)
    {
        lock (_gate)
        {
            var isInUse = _loaded == id;
            if (!TryLoad(id, out _))
            {
                return [];
            }

            var names = BassAsio.GetInfo(out var info)
                ? Enumerable.Range(0, info.Outputs)
                    .Select(channel => BassAsio.ChannelGetInfo(false, channel, out var details) ? details.Name : "")
                    .ToList()
                : [];
            if (!isInUse)
            {
                // Other apps may want it, as nothing plays to it.
                Unload();
            }

            return names;
        }
    }

    /// <summary>Opens the settings window of a driver.</summary>
    /// <param name="id">The driver.</param>
    /// <returns><see langword="false"/> when it has none or does not load.</returns>
    public bool TryShowPanel(string id)
    {
        lock (_gate)
        {
            if (_isPanelOpen)
            {
                return true;
            }

            if (!TryLoad(id, out _))
            {
                return false;
            }

            _isPanelOpen = true;
        }

        try
        {
            // Not under the lock: with some drivers the call only returns once the window is closed.
            return BassAsio.ControlPanel();
        }
        finally
        {
            FinishPanel();
        }
    }

    /// <summary>Unloads the driver, or has that wait until its settings window is closed.</summary>
    public void Unload()
    {
        lock (_gate)
        {
            if (_isPanelOpen)
            {
                _isUnloadDue = true;
                return;
            }

            if (_loaded.Length > 0)
            {
                _loaded = "";
                BassAsio.Free();
            }
        }
    }

    public void Dispose() => Unload();

    // Whoever plays by now opens the driver again, which unloads it first.
    private void FinishPanel()
    {
        Action? changed;
        lock (_gate)
        {
            _isPanelOpen = false;
            if (!_isUnloadDue)
            {
                return;
            }

            _isUnloadDue = false;
            changed = Changed;
            if (changed is null)
            {
                Unload();
            }
        }

        changed?.Invoke();
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Names of ASIO drivers may be garbled: {Error}")]
    private partial void LogNamesInCodePage(Errors error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "ASIO driver {Driver} did not load: {Error}")]
    private partial void LogNotLoaded(string driver, Errors error);
}
