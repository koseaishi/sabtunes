using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.Infrastructure.Appearance;

/// <summary>
/// Keeps themes as small JSON files: the theme in use in <c>theme.json</c>, saved themes in <c>themes\</c>.
/// </summary>
internal sealed partial class JsonThemeStore : IThemeStore
{
    private const string FileFormat = "sabtunes-theme";
    private const int FileVersion = 1;
    private const string ThemeExtension = ".json";
    private const int MaxFileNameLength = 80;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly string _activePath;
    private readonly string _themesRoot;
    private readonly ILogger<JsonThemeStore> _logger;

    public JsonThemeStore(StoragePaths paths, ILogger<JsonThemeStore> logger)
    {
        _activePath = paths.ActiveThemePath;
        _themesRoot = paths.ThemesRoot;
        _logger = logger;
    }

    public Theme? LoadActive() => File.Exists(_activePath) ? ReadFile(_activePath) : null;

    public void SaveActive(Theme theme) => WriteFile(theme, _activePath);

    public IReadOnlyList<Theme> LoadAllSaved() =>
        EnumerateSaved()
            .Select(saved => saved.Theme)
            .OrderBy(theme => theme.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    public Theme? LoadSaved(string name) =>
        EnumerateSaved().FirstOrDefault(saved => NameEquals(saved.Theme.Name, name))?.Theme;

    public void Save(Theme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);

        // A theme saved under another file name with the same display name is replaced, not duplicated.
        var existing = EnumerateSaved().FirstOrDefault(saved => NameEquals(saved.Theme.Name, theme.Name));
        WriteFile(theme, existing?.Path ?? Path.Join(_themesRoot, ToFileName(theme.Name) + ThemeExtension));
    }

    public void Delete(string name)
    {
        foreach (var saved in EnumerateSaved().Where(saved => NameEquals(saved.Theme.Name, name)))
        {
            File.Delete(saved.Path);
        }
    }

    public Theme? ReadFile(string path)
    {
        try
        {
            var file = JsonSerializer.Deserialize<ThemeFile>(File.ReadAllText(path), SerializerOptions);
            if (file is null || file.Format != FileFormat || file.Values is null)
            {
                LogNotATheme(path);
                return null;
            }

            return new Theme(file.Name ?? Path.GetFileNameWithoutExtension(path), file.Values);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            LogThemeUnreadable(path, ex.Message);
            return null;
        }
    }

    public void WriteFile(Theme theme, string path)
    {
        ArgumentNullException.ThrowIfNull(theme);

        var file = new ThemeFile
        {
            Format = FileFormat,
            Version = FileVersion,
            Name = theme.Name,
            Values = new Dictionary<string, string>(theme.Values, StringComparer.Ordinal),
        };

        // GetFullPath always has a directory part (at least the drive root), so this is never null.
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporaryPath = path + ".tmp";
        using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, file, SerializerOptions);

            // Reach the disk before the swap, so a power cut cannot leave an empty theme behind.
            stream.Flush(flushToDisk: true);
        }

        File.Move(temporaryPath, path, overwrite: true);
    }

    // Names come from inside the files, so a theme renamed by hand keeps its new name.
    private IEnumerable<SavedTheme> EnumerateSaved()
    {
        if (!Directory.Exists(_themesRoot))
        {
            yield break;
        }

        foreach (var path in Directory.EnumerateFiles(_themesRoot, "*" + ThemeExtension))
        {
            if (ReadFile(path) is { } theme)
            {
                yield return new SavedTheme(theme, path);
            }
        }
    }

    private static bool NameEquals(string left, string right) =>
        string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string ToFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(name.Length);
        foreach (var character in name.Trim())
        {
            builder.Append(Array.IndexOf(invalid, character) >= 0 ? '_' : character);
        }

        var fileName = builder.ToString().TrimEnd('.', ' ');
        if (fileName.Length > MaxFileNameLength)
        {
            fileName = fileName[..MaxFileNameLength];
        }

        return fileName.Length == 0 ? "theme" : fileName;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Theme file {Path} is unreadable: {Reason}")]
    private partial void LogThemeUnreadable(string path, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Path} is not a Sabtunes theme file")]
    private partial void LogNotATheme(string path);

    private sealed record SavedTheme(Theme Theme, string Path);

    private sealed class ThemeFile
    {
        public string? Format { get; set; }

        public int Version { get; set; }

        public string? Name { get; set; }

        public Dictionary<string, string>? Values { get; set; }
    }
}
