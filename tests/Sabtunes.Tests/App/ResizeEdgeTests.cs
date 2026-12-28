using System.Windows;
using System.Windows.Input;
using Sabtunes.App.Controls;

namespace Sabtunes.Tests.App;

/// <summary>
/// The edges between the panels, which show that they can be dragged only once the pointer rests on them.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class ResizeEdgeTests(WpfApplicationFixture wpf) : IDisposable
{
    private readonly LibraryWindow _library = new(wpf);

    public void Dispose() => _library.Dispose();

    [Fact]
    public Task Pointer_RestingOnTheEdge_ShowsTheHintAfterAMoment() => _library.RunAsync(async (window, _) =>
    {
        var edge = window.RightPanelEdge;

        Raise(edge, Mouse.MouseEnterEvent);
        Assert.False(edge.IsHinted);
        Assert.Null(edge.Cursor);

        await LibraryWindow.WaitUntilAsync(() => edge.IsHinted);
        Assert.Equal(Cursors.SizeWE, edge.Cursor);

        Raise(edge, Mouse.MouseLeaveEvent);
        Assert.False(edge.IsHinted);
        Assert.Null(edge.Cursor);
    });

    [Fact]
    public Task Pointer_PassingOverTheEdge_NeverShowsTheHint() => _library.RunAsync(async (window, _) =>
    {
        var edge = window.RightPanelEdge;

        Raise(edge, Mouse.MouseEnterEvent);
        Raise(edge, Mouse.MouseLeaveEvent);
        await Task.Delay(500);

        Assert.False(edge.IsHinted);
    });

    private static void Raise(ResizeEdge edge, RoutedEvent routedEvent) =>
        edge.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = routedEvent });
}
