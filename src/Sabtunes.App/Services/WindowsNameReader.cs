using Sabtunes.Core.Application.Library;
using Windows.Globalization;

namespace Sabtunes.App.Services;

/// <summary>
/// Reads Japanese names with the dictionary that comes with Windows. Without Japanese in Windows it reads none.
/// </summary>
public sealed class WindowsNameReader : INameReader
{
    public Task<IReadOnlyDictionary<string, string>> ReadAsync(IReadOnlyCollection<string> names, CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<IReadOnlyDictionary<string, string>>(TaskCreationOptions.RunContinuationsAsynchronously);

        // The dictionary only works on a single-threaded apartment, which the thread pool does not have, and is too slow
        // for the UI thread.
        var thread = new Thread(() =>
        {
            try
            {
                completion.SetResult(Read(names, cancellationToken));
            }
            catch (OperationCanceledException)
            {
                completion.SetCanceled(cancellationToken);
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        })
        {
            IsBackground = true,
            Name = nameof(WindowsNameReader),
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static Dictionary<string, string> Read(IReadOnlyCollection<string> names, CancellationToken cancellationToken)
    {
        var readings = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var reading = string.Concat(JapanesePhoneticAnalyzer.GetWords(name).Select(word => word.YomiText));
            if (reading.Length > 0)
            {
                readings[name] = reading;
            }
        }

        return readings;
    }
}
