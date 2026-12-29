using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Playlists;

namespace Sabtunes.Infrastructure.Playlists;

/// <summary>
/// Finds the playlists in the folders of MusicBee's libraries.
/// </summary>
public sealed partial class MusicBeePlaylists : IMusicBeePlaylists
{
    private const string SettingsFiles = "MusicBee*Settings.ini";
    private const string PlaylistFolder = "Playlists";
    private const string LibraryElement = "ENV_LibPath";
    private const string OtherLibrariesElement = "ENV_KnownLib";

    private readonly MusicBeeFolders _folders;
    private readonly ILogger<MusicBeePlaylists> _logger;

    /// <summary>Initializes a new instance of the <see cref="MusicBeePlaylists"/> class.</summary>
    /// <param name="folders">Where MusicBee keeps its files.</param>
    /// <param name="logger">The logger.</param>
    public MusicBeePlaylists(MusicBeeFolders folders, ILogger<MusicBeePlaylists> logger)
    {
        _folders = folders;
        _logger = logger;
    }

    /// <inheritdoc/>
    public ForeignPlaylists Find()
    {
        var playlists = new List<ForeignPlaylist>();
        var unreadableCount = 0;
        foreach (var path in FindLibraries().SelectMany(library => ListFiles(Path.Join(library, PlaylistFolder))))
        {
            if (TryRead(path) is not { } playlist)
            {
                unreadableCount++;
            }
            else if (playlist.Paths.Count > 0)
            {
                playlists.Add(playlist);
            }
        }

        return new ForeignPlaylists(playlists.OrderBy(playlist => playlist.Name, StringComparer.CurrentCultureIgnoreCase).ToList(), unreadableCount);
    }

    private HashSet<string> FindLibraries()
    {
        var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.TrimEndingDirectorySeparator(_folders.UsualLibrary) };
        if (Directory.Exists(_folders.Settings))
        {
            foreach (var file in Directory.EnumerateFiles(_folders.Settings, SettingsFiles))
            {
                libraries.UnionWith(ReadLibraries(file).Where(Path.IsPathFullyQualified).Select(Path.TrimEndingDirectorySeparator));
            }
        }

        return libraries;
    }

    // Despite the name of the file, it is XML, but with control characters in the values, which XML does not allow.
    private List<string> ReadLibraries(string settingsFile)
    {
        try
        {
            var text = File.ReadAllText(settingsFile).Where(character => XmlConvert.IsXmlChar(character) || char.IsSurrogate(character));
            using var reader = XmlReader.Create(new StringReader(string.Concat(text)), new XmlReaderSettings { CheckCharacters = false });
            var settings = XDocument.Load(reader).Root;
            return settings is null
                ? []
                : settings.Elements(LibraryElement).Concat(settings.Elements(OtherLibrariesElement).Elements()).Select(element => element.Value).ToList();
        }
        catch (Exception ex) when (ex is XmlException or IOException or UnauthorizedAccessException)
        {
            LogUnreadable(settingsFile, ex.Message);
            return [];
        }
    }

    private string[] ListFiles(string folder)
    {
        try
        {
            return Directory.Exists(folder)
                ? Directory.GetFiles(
                    folder, "*" + MusicBeePlaylistFormat.Extension, new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A network drive may drop out; the other libraries are still there.
            LogUnreadable(folder, ex.Message);
            return [];
        }
    }

    private ForeignPlaylist? TryRead(string path)
    {
        try
        {
            if (MusicBeePlaylistFormat.TryParse(File.ReadAllBytes(path), out var songs))
            {
                return new ForeignPlaylist(Path.GetFileNameWithoutExtension(path), songs);
            }

            LogUnreadable(path, "it is laid out in another way");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogUnreadable(path, ex.Message);
        }

        return null;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read {Path} of MusicBee: {Reason}")]
    private partial void LogUnreadable(string path, string reason);
}
