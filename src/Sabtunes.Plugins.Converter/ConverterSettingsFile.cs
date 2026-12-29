using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Sabtunes.Plugins.Converter;

/// <summary>
/// Keeps the settings in the plugin's own folder.
/// </summary>
/// <param name="folder">The plugin's folder.</param>
/// <param name="logger">The plugin's log.</param>
internal sealed partial class ConverterSettingsFile(string folder, ILogger logger)
{
    private readonly string _path = Path.Join(folder, "settings.json");
    private readonly ILogger _logger = logger;

    /// <summary>Reads the settings.</summary>
    /// <returns>The settings; the defaults when there are none or they cannot be read.</returns>
    public ConverterSettings Load()
    {
        try
        {
            return File.Exists(_path) ? JsonSerializer.Deserialize<ConverterSettings>(File.ReadAllText(_path)) ?? new() : new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            LogNotRead(_path, ex.Message);
            return new();
        }
    }

    /// <summary>Writes the settings. A failure is only logged: they still hold until the window closes.</summary>
    /// <param name="settings">The settings.</param>
    public void Save(ConverterSettings settings)
    {
        try
        {
            var unfinished = _path + ".tmp";
            File.WriteAllText(unfinished, JsonSerializer.Serialize(settings));
            File.Move(unfinished, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogNotSaved(_path, ex.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The settings {Path} could not be read: {Reason}")]
    private partial void LogNotRead(string path, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The settings {Path} could not be saved: {Reason}")]
    private partial void LogNotSaved(string path, string reason);
}
