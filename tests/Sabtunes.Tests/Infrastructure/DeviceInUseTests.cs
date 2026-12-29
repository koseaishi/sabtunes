using Sabtunes.Infrastructure.Audio.Output;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Infrastructure;

public sealed class DeviceInUseTests
{
    private const string Headphones = "headphones";
    private const string Speakers = "speakers";

    private readonly ManualTimeProvider _clock = new();

    [Fact]
    public void Gone_TheDeviceItself_IsLost() =>
        Assert.Equal(DeviceFate.Lost, Create(followsWindows: false).Take(Notice(DeviceNoticeKind.Gone, Headphones)));

    [Fact]
    public void Gone_AnotherDevice_ChangesNothing() =>
        Assert.Equal(DeviceFate.Unaffected, Create(followsWindows: true).Take(Notice(DeviceNoticeKind.Gone, Speakers)));

    [Fact]
    public void Gone_JustAfterWindowsMovedOn_IsStillLost()
    {
        var device = Create(followsWindows: true);

        Assert.Equal(DeviceFate.Moved, device.Take(Notice(DeviceNoticeKind.BecameDefault, Speakers)));

        Assert.Equal(DeviceFate.Lost, device.Take(Notice(DeviceNoticeKind.Gone, Headphones)));
    }

    [Fact]
    public void Gone_AfterTheOutputWasOpenedOnTheNextDevice_IsStillLost_Once()
    {
        var device = Create(followsWindows: true);
        device.Take(Notice(DeviceNoticeKind.BecameDefault, Speakers));
        device.Use(Speakers);

        Assert.Equal(DeviceFate.Lost, device.Take(Notice(DeviceNoticeKind.Gone, Headphones)));
        Assert.Equal(DeviceFate.Unaffected, device.Take(Notice(DeviceNoticeKind.Gone, Headphones)));
    }

    [Fact]
    public void Gone_AfterReopeningFoundAnotherDevice_IsStillLost()
    {
        var device = Create(followsWindows: true);
        device.Use(Speakers);

        Assert.Equal(DeviceFate.Lost, device.Take(Notice(DeviceNoticeKind.Gone, Headphones)));
    }

    [Fact]
    public void Gone_LongAfterTheUserSwitchedDevices_ChangesNothing()
    {
        var device = Create(followsWindows: true);
        device.Take(Notice(DeviceNoticeKind.BecameDefault, Speakers));
        _clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(DeviceFate.Unaffected, device.Take(Notice(DeviceNoticeKind.Gone, Headphones)));
        Assert.Equal(DeviceFate.Lost, device.Take(Notice(DeviceNoticeKind.Gone, Speakers)));
    }

    [Fact]
    public void BecameDefault_WhenTheUserPickedADevice_ChangesNothing() =>
        Assert.Equal(DeviceFate.Unaffected, Create(followsWindows: false).Take(Notice(DeviceNoticeKind.BecameDefault, Speakers)));

    private static DeviceNotice Notice(DeviceNoticeKind kind, string id) => new(kind, id, id);

    private DeviceInUse Create(bool followsWindows)
    {
        var device = new DeviceInUse(followsWindows, _clock);
        device.Use(Headphones);
        return device;
    }
}
