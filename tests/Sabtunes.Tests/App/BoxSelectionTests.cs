using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Sabtunes.App.Views;

namespace Sabtunes.Tests.App;

/// <summary>
/// Drags a selection box over a real list, off screen. Rows are 20 px tall, so a box from y 5 to y 65 touches
/// rows 0 to 3.
/// </summary>
public sealed class BoxSelectionTests
{
    private const double RowHeight = 20;

    [Fact]
    public void Box_SelectsTheRowsItTouches_AndFollowsTheCorner()
    {
        var (touched, shrunk, afterEnd, flagged) = StaThread.Run(() =>
        {
            var (window, list) = CreateList();
            try
            {
                list.SelectedItems.Add(list.Items[50]);

                BoxSelection.Begin(list, new Point(150, 5), captureMouse: false);
                BoxSelection.Update(list, new Point(160, 65));
                var touched = Selected(list);
                var during = DragItems.GetIsSelectingOnly(list);

                BoxSelection.Update(list, new Point(160, 25));
                var shrunk = Selected(list);

                BoxSelection.End(list);
                return (touched, shrunk, Selected(list), (during, DragItems.GetIsSelectingOnly(list)));
            }
            finally
            {
                window.Close();
            }
        });

        // Without Ctrl the box replaces the old selection (row 50).
        Assert.Equal(["Row 0", "Row 1", "Row 2", "Row 3"], touched);
        Assert.Equal(["Row 0", "Row 1"], shrunk);
        Assert.Equal(shrunk, afterEnd);

        // The album grid reads this to keep the album panel as it is while a box selects.
        Assert.Equal((true, false), flagged);
    }

    [Fact]
    public void Box_HeldBelowTheList_ScrollsAndKeepsGrowing()
    {
        var (selected, offset) = StaThread.Run(() =>
        {
            var (window, list) = CreateList();
            try
            {
                BoxSelection.Begin(list, new Point(150, 5), captureMouse: false);
                BoxSelection.Update(list, new Point(150, list.ActualHeight + 30));
                for (var tick = 0; tick < 10; tick++)
                {
                    BoxSelection.ScrollStep(list);
                }

                var scroller = (ScrollViewer)((Border)VisualTreeHelper.GetChild(list, 0)).Child;
                var result = (Selected(list), scroller.VerticalOffset);
                BoxSelection.End(list);
                return result;
            }
            finally
            {
                window.Close();
            }
        });

        Assert.True(offset > 0);
        Assert.True(selected.Count > 10, $"only {selected.Count} rows");

        // Contiguous from the start row: nothing scrolled past was dropped.
        Assert.Equal(Enumerable.Range(0, selected.Count).Select(i => $"Row {i}"), selected);
    }

    [Fact]
    public void PressOnHighlightedText_WalksUpThroughTheRun()
    {
        var parent = StaThread.Run(() =>
        {
            var run = new Run("match");
            var text = new TextBlock();
            text.Inlines.Add(run);
            return VisualTreeSearch.ParentOf(run) == text;
        });

        Assert.True(parent);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(150, false)]
    public void PressOnText_OnlyTheLettersCount(double x, bool onText)
    {
        var result = StaThread.Run(() =>
        {
            var text = new TextBlock { Text = "Hi", Width = 200 };
            var window = OffScreen(text);
            try
            {
                return DragItems.IsOnText(text, new Point(x, 5));
            }
            finally
            {
                window.Close();
            }
        });

        Assert.Equal(onText, result);
    }

    private static (Window Window, ListBox List) CreateList()
    {
        var list = new ListBox
        {
            SelectionMode = SelectionMode.Extended,
            ItemsSource = Enumerable.Range(0, 100).Select(i => $"Row {i}").ToList(),
            ItemContainerStyle = new Style(typeof(ListBoxItem))
            {
                Setters =
                {
                    new Setter(FrameworkElement.HeightProperty, RowHeight),
                    new Setter(Control.PaddingProperty, new Thickness(0)),
                    new Setter(Control.BorderThicknessProperty, new Thickness(0)),
                },
            },
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
        };
        VirtualizingPanel.SetScrollUnit(list, ScrollUnit.Pixel);
        list.Resources["SelectionBoxFillBrush"] = Brushes.Gray;
        list.Resources["SelectionBoxBorderBrush"] = Brushes.White;
        var window = OffScreen(list);
        return (window, list);
    }

    private static Window OffScreen(UIElement content)
    {
        var window = new Window
        {
            Content = content,
            Width = 300,
            Height = 200,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -20000,
            Top = -20000,
            ShowActivated = false,
            ShowInTaskbar = false,
        };
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private static List<string> Selected(ListBox list) =>
        list.SelectedItems.Cast<string>().OrderBy(row => int.Parse(row[4..], System.Globalization.CultureInfo.InvariantCulture)).ToList();
}
