using System.Text.Json;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.Infrastructure.Settings;

/// <summary>
/// Keeps user settings in a JSON file.
/// </summary>
internal sealed partial class JsonUserSettingsStore : IUserSettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    private readonly string _path;
    private readonly ILogger<JsonUserSettingsStore> _logger;

    public JsonUserSettingsStore(StoragePaths paths, ILogger<JsonUserSettingsStore> logger)
    {
        _path = paths.SettingsPath;
        _logger = logger;
    }

    public UserSettings Load()
    {
        if (!File.Exists(_path))
        {
            return new UserSettings();
        }

        try
        {
            var json = File.ReadAllText(_path);
            return JsonSerializer.Deserialize<UserSettings>(json, SerializerOptions) ?? new UserSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            LogSettingsUnreadable(_path, ex.Message);
            return new UserSettings();
        }
    }

    public void Save(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temporaryPath = _path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, SerializerOptions));
        File.Move(temporaryPath, _path, overwrite: true);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Settings file {Path} is invalid, using defaults: {Reason}")]
    private partial void LogSettingsUnreadable(string path, string reason);
}
