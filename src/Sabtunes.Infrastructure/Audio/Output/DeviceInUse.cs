namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// Knows which device is playing, and tells from the news about devices whether it was lost. It outlives the outputs
/// that are opened for the same choice, so that nothing is missed while one is opened again. Thread-safe.
/// </summary>
internal sealed class DeviceInUse
{
    // Windows may name its new device just before it reports that the old one is gone.
    private static readonly TimeSpan HandoverTime = TimeSpan.FromSeconds(2);

    private readonly object _gate = new();
    private readonly bool _followsWindows;
    private readonly TimeProvider _clock;
    private string _id = "";
    private string _previousId = "";
    private long _movedAt;

    /// <summary>Initializes a new instance of the <see cref="DeviceInUse"/> class.</summary>
    /// <param name="followsWindows">Whether the sound goes wherever Windows plays to.</param>
    /// <param name="clock">Tells the time.</param>
    public DeviceInUse(bool followsWindows, TimeProvider clock)
    {
        _followsWindows = followsWindows;
        _clock = clock;
    }

    /// <summary>Takes in which device was opened.</summary>
    /// <param name="id">The Windows id of the device, or empty when Windows does not know it.</param>
    public void Use(string id)
    {
        lock (_gate)
        {
            if (id != _id)
            {
                MoveTo(id);
            }
        }
    }

    /// <summary>Takes in what happened to some device. A loss is told once.</summary>
    /// <param name="notice">The news.</param>
    /// <returns>What it means for the device in use.</returns>
    public DeviceFate Take(DeviceNotice notice)
    {
        lock (_gate)
        {
            var fate = Judge(notice);
            if (fate == DeviceFate.Moved)
            {
                MoveTo(notice.EndpointId);
            }
            else if (fate == DeviceFate.Lost)
            {
                _id = "";
                _previousId = "";
            }

            return fate;
        }
    }

    private DeviceFate Judge(DeviceNotice notice)
    {
        if (_id.Length == 0)
        {
            return DeviceFate.Unaffected;
        }

        if (notice.Kind == DeviceNoticeKind.Gone)
        {
            var hasJustMovedAway = notice.EndpointId == _previousId && _clock.GetElapsedTime(_movedAt) < HandoverTime;
            return notice.EndpointId == _id || hasJustMovedAway ? DeviceFate.Lost : DeviceFate.Unaffected;
        }

        return notice.Kind == DeviceNoticeKind.BecameDefault && _followsWindows && notice.EndpointId != _id
            ? DeviceFate.Moved
            : DeviceFate.Unaffected;
    }

    private void MoveTo(string id)
    {
        _previousId = _id;
        _id = id;
        _movedAt = _clock.GetTimestamp();
    }
}
