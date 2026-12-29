using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.Services;

namespace Sabtunes.Tests.App;

/// <summary>
/// Files that go from one start of the app to another.
/// </summary>
public sealed class FileHandoverTests
{
    private readonly string _name = $"Sabtunes.Tests.{Guid.NewGuid():N}";

    [Fact]
    public async Task TrySend_FilesFromLaterStarts_ArriveInTheFirst()
    {
        using var first = new FileHandover(_name);
        using var second = new FileHandover(_name);
        using var third = new FileHandover(_name);
        var receiving = first.ReceiveAsync(NullLogger.Instance);
        Assert.False(first.CanSend);
        Assert.False(first.TrySend([@"C:\M\a.mp3"]));

        Assert.True(await Task.Run(() => second.TrySend([@"C:\音楽\ん.flac", @"C:\M\b.mp3"])));
        Assert.True(await Task.Run(() => third.TrySend([@"C:\M\c.mp3"])));

        using var timeout = new CancellationTokenSource(LibraryWindow.Timeout);
        Assert.Equal([@"C:\音楽\ん.flac", @"C:\M\b.mp3"], await first.Files.ReadAsync(timeout.Token));
        Assert.Equal([@"C:\M\c.mp3"], await first.Files.ReadAsync(timeout.Token));

        first.Dispose();
        await receiving.WaitAsync(LibraryWindow.Timeout);
    }

    [Fact]
    public void Create_OtherAppCannotBeReached_OpensTheFilesItself()
    {
        var security = new MutexSecurity();
        security.AddAccessRule(new MutexAccessRule(WindowsIdentity.GetCurrent().User!, MutexRights.FullControl, AccessControlType.Deny));
        using var elevated = MutexAcl.Create(initiallyOwned: false, $@"Local\{_name}", out _, security);

        using var handover = new FileHandover(_name);

        Assert.False(handover.CanSend);
        Assert.False(handover.TrySend([@"C:\M\a.mp3"]));
    }

    [Fact]
    public async Task Receive_FirstCloses_AnotherCarriesOn()
    {
        var first = new FileHandover(_name);
        using var second = new FileHandover(_name);
        var firstReceiving = first.ReceiveAsync(NullLogger.Instance);
        var secondReceiving = second.ReceiveAsync(NullLogger.Instance);
        first.Dispose();
        await firstReceiving.WaitAsync(LibraryWindow.Timeout);

        using var third = new FileHandover(_name);
        Assert.True(await Task.Run(() => third.TrySend([@"C:\M\c.mp3"])));

        using var timeout = new CancellationTokenSource(LibraryWindow.Timeout);
        Assert.Equal([@"C:\M\c.mp3"], await second.Files.ReadAsync(timeout.Token));
        second.Dispose();
        await secondReceiving.WaitAsync(LibraryWindow.Timeout);
    }
}
