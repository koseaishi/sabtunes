namespace Sabtunes.Tests.App;

/// <summary>
/// Runs WPF code on its own STA thread, which every WPF element needs and test threads are not.
/// </summary>
internal static class StaThread
{
    public static T Run<T>(Func<T> action)
    {
        T? result = default;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null)
        {
            throw new InvalidOperationException("The view code failed: " + failure.Message, failure);
        }

        return result!;
    }
}
