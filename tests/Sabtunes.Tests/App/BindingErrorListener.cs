using System.Diagnostics;

namespace Sabtunes.Tests.App;

/// <summary>
/// Collects WPF binding errors, which are otherwise only written to the debug output.
/// </summary>
internal sealed class BindingErrorListener : TraceListener
{
    private readonly List<string> _messages = [];

    private BindingErrorListener()
    {
    }

    public static BindingErrorListener Attach()
    {
        var listener = new BindingErrorListener();
        PresentationTraceSources.Refresh();
        PresentationTraceSources.DataBindingSource.Listeners.Add(listener);
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
        return listener;
    }

    public void AssertNone() => Assert.True(_messages.Count == 0, string.Join(Environment.NewLine, _messages.Distinct()));

    public override void Write(string? message)
    {
    }

    public override void WriteLine(string? message)
    {
        if (message is not null && !IsAboutRecycledTile(message))
        {
            _messages.Add(message);
        }
    }

    // A virtualized list takes tiles out of the window before it reuses them. Bindings that look for the list around
    // them report that, and work again once the tile is back.
    private static bool IsAboutRecycledTile(string message) =>
        (message.Contains("AncestorType='System.Windows.Controls.ItemsControl'", StringComparison.Ordinal)
            && message.Contains("target element is 'ListViewItem'", StringComparison.Ordinal))
        || (message.Contains("AncestorType='System.Windows.Controls.ListView'", StringComparison.Ordinal)
            && message.Contains("target element is 'MouseBinding'", StringComparison.Ordinal));

    protected override void Dispose(bool disposing)
    {
        PresentationTraceSources.DataBindingSource.Listeners.Remove(this);
        base.Dispose(disposing);
    }
}
