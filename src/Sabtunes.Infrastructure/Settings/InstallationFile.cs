using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.Infrastructure.Settings;

/// <summary>
/// Reads the id the setup wrote beside the program.
/// </summary>
internal sealed partial class InstallationFile : IInstallation
{
    private readonly Lazy<string> _id;
    private readonly ILogger<InstallationFile> _logger;

    public InstallationFile(StoragePaths paths, ILogger<InstallationFile> logger)
    {
        _logger = logger;
        _id = new Lazy<string>(() => Read(paths.InstallationIdPath));
    }

    public string Id => _id.Value;

    private string Read(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path).Trim() : "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogNotRead(path, ex.Message);
            return "";
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read {Path}: {Reason}")]
    private partial void LogNotRead(string path, string reason);
}
