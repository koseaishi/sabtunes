using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sabtunes.App.Controls;

namespace Sabtunes.Tests.App;

/// <summary>
/// The queue's list style on plain items, in a window off screen.
/// </summary>
[Collection(WpfApplicationTests.Name)]
public sealed class RestingRowsPanelTests(WpfApplicationFixture wpf)
{
    // At rest for this many frames in a row, about half a second, nothing is about to move any more.
    private const int FramesAtRest = 30;

    private readonly ObservableCollection<string> _items = [.. Enumerable.Range(0, 1000).Select(i => $"row {i}")];

    [Theory]
    [InlineData(0)]
    [InlineData(500)]
    [InlineData(999)]
    public Task FirstLayout_RestItemIsAtTheTop(int index) => RunAsync(_items[index], (list, _) =>
    {
        Assert.Equal(0, TopOf(list, _items[index])!.Value, 1);
        Assert.InRange(OffScreen.Descendants<ListBoxItem>(list).Count(), 1, 30);
        return Task.CompletedTask;
    });

    [Fact]
    public Task RestItem_Changes_GlidesToTheTop() => RunAsync(_items[0], async (list, _) =>
    {
        RestingRowsPanel.SetRestItem(list, _items[998]);
        await SettleAsync(list);

        Assert.Equal(0, TopOf(list, _items[998])!.Value, 1);
    });

    [Fact]
    public Task RestItem_ChangesWhileTheMouseIsPressed_GlidesOnceReleased() => RunAsync(_items[0], async (list, _) =>
    {
        var isPressed = true;
        OffScreen.Descendants<MagneticScrollViewer>(list).Single().IsMousePressed = () => isPressed;

        RestingRowsPanel.SetRestItem(list, _items[500]);
        await SettleAsync(list);
        Assert.Equal(0, Panel(list).VerticalOffset);

        isPressed = false;
        await SettleAsync(list);
        Assert.Equal(0, TopOf(list, _items[500])!.Value, 1);
    });

    [Fact]
    public Task RowRemovedBelowTheView_ScrolledUp_ViewStaysInPlace() => RunAsync(_items[500], (list, window) =>
    {
        var panel = Panel(list);
        panel.SetVerticalOffset(100 * panel.RowHeight);
        OffScreen.Flush(window);

        _items.RemoveAt(300);
        OffScreen.Flush(window);

        Assert.Equal(0, TopOf(list, _items[100])!.Value, 1);
        return Task.CompletedTask;
    });

    [Fact]
    public Task RowsRemovedAndAddedAbove_RestItemStaysInPlace() => RunAsync(_items[500], (list, window) =>
    {
        var rest = _items[500];
        _items.RemoveAt(3);
        _items.RemoveAt(499 - 1);
        OffScreen.Flush(window);
        Assert.Equal(0, TopOf(list, rest)!.Value, 1);

        _items.Insert(0, "new");
        OffScreen.Flush(window);
        Assert.Equal(0, TopOf(list, rest)!.Value, 1);
        return Task.CompletedTask;
    });

    [Fact]
    public Task EditsInView_RowsShowTheRightItemsInOrder() => RunAsync(_items[10], (list, window) =>
    {
        _items.Move(12, 15);
        _items.Move(16, 11);
        _items.RemoveAt(13);
        _items.Insert(12, "new");
        _items[14] = "replaced";
        OffScreen.Flush(window);

        var height = Panel(list).RowHeight;
        var shown = OffScreen.Descendants<ListBoxItem>(list).OrderBy(row => TopOf(row, list)).ToList();
        var first = _items.IndexOf((string)shown[0].DataContext);
        for (var i = 0; i < shown.Count; i++)
        {
            Assert.Equal(_items[first + i], shown[i].DataContext);
            Assert.Equal((first + i - _items.IndexOf("row 10")) * height, TopOf(shown[i], list), 1);
        }

        _items.Clear();
        OffScreen.Flush(window);
        Assert.Empty(OffScreen.Descendants<ListBoxItem>(list));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Wheel_ScrollingUpAndBack_CatchesAtTheRestItem() => RunAsync(_items[500], async (list, _) =>
    {
        var panel = Panel(list);
        Wheel(list, 120);
        await SettleAsync(list);
        Assert.True(panel.VerticalOffset < panel.RestOffset);

        // A little less than the way back.
        Wheel(list, -90);
        await SettleAsync(list);
        Assert.Equal(panel.RestOffset, panel.VerticalOffset, 1);

        Wheel(list, -120);
        await SettleAsync(list);
        Assert.True(panel.VerticalOffset > panel.RestOffset);
    });

    [Fact]
    public Task ScrollIntoView_FarAway_ShowsTheRow() => RunAsync(_items[0], (list, window) =>
    {
        list.ScrollIntoView(_items[800]);
        OffScreen.Flush(window);

        Assert.InRange(TopOf(list, _items[800])!.Value, 0, list.ActualHeight - Panel(list).RowHeight + 1);
        return Task.CompletedTask;
    });

    private Task RunAsync(string restItem, Func<ListBox, Window, Task> body) => wpf.RunAsync(async () =>
    {
        var list = new ListBox { ItemsSource = _items, Style = (Style)Application.Current.FindResource("RestingTrackListStyle") };
        list.ItemContainerStyle = (Style)Application.Current.FindResource("TrackRowContainerStyle");
        RestingRowsPanel.SetRestItem(list, restItem);
        var window = new Window { Content = list, Width = 300, Height = 330 };
        OffScreen.Show(window);
        try
        {
            OffScreen.Flush(window);
            await body(list, window);
        }
        finally
        {
            window.Close();
        }
    });

    // Counts frames instead of time: on a busy computer there can be too few of them for a glide to end in time.
    private static async Task SettleAsync(ListBox list)
    {
        var panel = Panel(list);
        var offset = panel.VerticalOffset;
        var framesAtRest = 0;
        void OnRendering(object? sender, EventArgs e)
        {
            framesAtRest = panel.VerticalOffset == offset ? framesAtRest + 1 : 0;
            offset = panel.VerticalOffset;
        }

        CompositionTarget.Rendering += OnRendering;
        try
        {
            await LibraryWindow.WaitUntilAsync(() => framesAtRest >= FramesAtRest);
        }
        finally
        {
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    private static void Wheel(ListBox list, int delta) =>
        OffScreen.Descendants<MagneticScrollViewer>(list).Single().RaiseEvent(
            new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta) { RoutedEvent = UIElement.MouseWheelEvent });

    private static RestingRowsPanel Panel(ListBox list) => OffScreen.Descendants<RestingRowsPanel>(list).Single();

    private static double? TopOf(ListBox list, string item) =>
        list.ItemContainerGenerator.ContainerFromItem(item) is ListBoxItem row ? TopOf(row, list) : null;

    private static double TopOf(ListBoxItem row, ListBox list) => row.TranslatePoint(default, list).Y;
}
