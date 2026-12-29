namespace Sabtunes.Tests.Fakes;

/// <summary>
/// A busy UI thread: what is posted to it waits until the test lets it run.
/// </summary>
internal sealed class HeldBackContext : SynchronizationContext
{
    private readonly List<Action> _waiting = [];

    public int WaitingCount
    {
        get
        {
            lock (_waiting)
            {
                return _waiting.Count;
            }
        }
    }

    public override void Post(SendOrPostCallback d, object? state)
    {
        lock (_waiting)
        {
            _waiting.Add(() => d(state));
        }
    }

    public void RunWaiting()
    {
        Action[] actions;
        lock (_waiting)
        {
            actions = [.. _waiting];
            _waiting.Clear();
        }

        foreach (var action in actions)
        {
            action();
        }
    }
}
