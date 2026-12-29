using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Interop;

namespace Sabtunes.App.Services;

/// <summary>
/// Windows starts the app once for each file that is opened. Those starts hand their file to the app that runs already.
/// Of several running apps one takes the files, and another carries on when that one closes.
/// </summary>
internal sealed partial class FileHandover : IDisposable
{
    // The first one may still be starting.
    private static readonly TimeSpan ConnectTime = TimeSpan.FromSeconds(15);

    private static readonly TimeSpan RetryPause = TimeSpan.FromSeconds(1);

    private readonly string _name;

    // Only there to be found by later starts; nobody ever waits for it.
    private readonly Mutex? _mutex;
    private readonly Channel<IReadOnlyList<string>> _files = Channel.CreateUnbounded<IReadOnlyList<string>>();
    private readonly CancellationTokenSource _closing = new();

    /// <summary>Initializes a new instance of the <see cref="FileHandover"/> class.</summary>
    /// <param name="name">The same for all that belong together.</param>
    public FileHandover(string name)
    {
        _name = name;
        try
        {
            _mutex = new Mutex(initiallyOwned: false, $@"Local\{name}", out var isFirst);
            CanSend = !isFirst;
        }
        catch (UnauthorizedAccessException)
        {
            // The other app runs as administrator and takes nothing from this one.
        }
    }

    /// <summary>Gets the name for the app of the current user, in this session of Windows.</summary>
    public static string NameForUser
    {
        get
        {
            using var process = Process.GetCurrentProcess();
            return $"Sabtunes.Files.{Environment.UserDomainName}.{Environment.UserName}.{process.SessionId}";
        }
    }

    /// <summary>Gets a value indicating whether another app is running that may take files.</summary>
    public bool CanSend { get; }

    /// <summary>Gets the files to open, as they come in.</summary>
    public ChannelReader<IReadOnlyList<string>> Files => _files.Reader;

    /// <summary>Hands files to the app that runs already. Blocks until it has them.</summary>
    /// <param name="paths">The full paths.</param>
    /// <returns><see langword="false"/> when it does not take them.</returns>
    public bool TrySend(IReadOnlyList<string> paths)
    {
        if (!CanSend)
        {
            return false;
        }

        try
        {
            using var pipe = new NamedPipeClientStream(".", _name, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(ConnectTime);

            // Only this one was started by the user just now, so only it may let the other window come to the front.
            NativeMethods.AllowSetForegroundWindow(NativeMethods.AnyProcess);
            using var writer = new StreamWriter(pipe, Encoding.UTF8);
            foreach (var path in paths)
            {
                writer.WriteLine(path);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException)
        {
            // The caller opens the files itself.
            return false;
        }
    }

    /// <summary>Adds files this app was started with.</summary>
    /// <param name="paths">The full paths.</param>
    public void Add(IReadOnlyList<string> paths) => _files.Writer.TryWrite(paths);

    /// <summary>Takes files from later starts, until this is disposed.</summary>
    /// <param name="logger">The logger.</param>
    /// <returns>A task that ends then.</returns>
    public Task ReceiveAsync(ILogger logger) => Task.Run(async () =>
    {
        while (!_closing.IsCancellationRequested)
        {
            try
            {
                await ReceiveOnceAsync(_closing.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_closing.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // Top of the background loop: the next file may well arrive.
                LogNotReceived(logger, ex);
                await Task.Delay(RetryPause).ConfigureAwait(false);
            }
        }
    });

    public void Dispose()
    {
        _closing.Cancel();
        _files.Writer.TryComplete();
        _mutex?.Dispose();
    }

    // Null while another app takes the files.
    private NamedPipeServerStream? TryCreatePipe()
    {
        try
        {
            return new NamedPipeServerStream(
                _name, PipeDirection.In, maxNumberOfServerInstances: 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private async Task ReceiveOnceAsync(CancellationToken cancellationToken)
    {
        if (TryCreatePipe() is not { } pipe)
        {
            await Task.Delay(RetryPause, cancellationToken).ConfigureAwait(false);
            return;
        }

        await using (pipe.ConfigureAwait(false))
        {
            await pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
            using var reader = new StreamReader(pipe, Encoding.UTF8);
            var text = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            _files.Writer.TryWrite(text.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not take a file from another start")]
    private static partial void LogNotReceived(ILogger logger, Exception exception);
}
