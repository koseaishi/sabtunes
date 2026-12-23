using Microsoft.Extensions.Logging;
using Serilog;

namespace Sabtunes.App.Hosting;

/// <summary>
/// Sends logs to a daily rolling file in <c>%LOCALAPPDATA%\Sabtunes\logs</c>.
/// </summary>
internal static class FileLoggingExtensions
{
    private const string AppFolderName = "Sabtunes";
    private const string LogFolderName = "logs";
    private const string LogFileName = "sabtunes-.log";
    private const int RetainedLogFileCount = 7;

    public static ILoggingBuilder AddSabtunesFileLogging(this ILoggingBuilder logging)
    {
        var logPath = Path.Join(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppFolderName,
            LogFolderName,
            LogFileName);

        var fileLogger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                logPath,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: RetainedLogFileCount,
                formatProvider: System.Globalization.CultureInfo.InvariantCulture)
            .CreateLogger();

        logging.ClearProviders();
        logging.AddSerilog(fileLogger, dispose: true);
        return logging;
    }
}
