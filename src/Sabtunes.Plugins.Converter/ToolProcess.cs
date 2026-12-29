using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Sabtunes.Plugins.Converter;

/// <summary>
/// Runs a command-line program without a window.
/// </summary>
internal static class ToolProcess
{
    private static readonly TimeSpan LongestEnd = TimeSpan.FromSeconds(2);

    public static async Task<ToolAnswer> RunAsync(string program, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var process = new Process { StartInfo = CreateStartInfo(program, arguments) };
        process.Start();
        LetOthersGoFirst(process);

        // The program is gone when Cancel returns: when Sabtunes closes, nothing after it is sure to run.
        await using var stopping = cancellationToken.Register(() => End(process));
        var output = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var problems = process.StandardError.ReadToEndAsync(CancellationToken.None);

        // Waited for even when stopped, because until then it holds the file it was writing.
        await process.WaitForExitAsync(CancellationToken.None);
        var answer = new ToolAnswer(process.ExitCode, await output, await problems);
        cancellationToken.ThrowIfCancellationRequested();
        return answer;
    }

    private static ProcessStartInfo CreateStartInfo(string program, IReadOnlyList<string> arguments) => new(program, arguments)
    {
        CreateNoWindow = true,
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        StandardOutputEncoding = Encoding.UTF8,
        StandardErrorEncoding = Encoding.UTF8,
    };

    // Music keeps playing smoothly while all cores convert.
    private static void LetOthersGoFirst(Process process)
    {
        try
        {
            process.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // It is done already.
        }
    }

    private static void End(Process process)
    {
        try
        {
            // What is on the PATH may only be a launcher of the real program.
            process.Kill(entireProcessTree: true);
            process.WaitForExit(LongestEnd);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or AggregateException)
        {
            // It ended by itself just now.
        }
    }
}
