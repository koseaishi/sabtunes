using System.Text;
using Microsoft.Win32;
using Sabtunes.Core.Application.Languages;

namespace Sabtunes.App.Services;

/// <summary>
/// Playlist file dialogs using the standard Windows dialogs.
/// </summary>
internal sealed class WpfPlaylistFiles : IPlaylistFiles
{
    private const string Extension = ".m3u8";

    // Players read .m3u8 as UTF-8; the byte order mark keeps old ones from guessing the system code page.
    private static readonly Encoding Utf8WithMark = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    public IReadOnlyList<string> PickFilesToImport()
    {
        var dialog = new OpenFileDialog
        {
            Filter = $"{Phrase.Of("Playlists")} (*.m3u8;*.m3u)|*.m3u8;*.m3u|{Phrase.Of("All files")} (*.*)|*.*",
            Multiselect = true,
            Title = Phrase.Of("Import playlists"),
        };
        return dialog.ShowDialog() == true ? dialog.FileNames : [];
    }

    public string? PickExportPath(string suggestedName)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safeName = new string(suggestedName.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        var dialog = new SaveFileDialog
        {
            Filter = $"{Phrase.Of("Playlists")} (*.m3u8)|*.m3u8",
            DefaultExt = Extension,
            FileName = safeName + Extension,
            Title = Phrase.Of("Export the playlist"),
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    // .m3u8 is UTF-8 by definition. An old .m3u saved in a local code page reads with wrong accented letters,
    // so its songs may not be found; that is rare enough not to guess encodings for.
    public Task<string> ReadAsync(string path) => File.ReadAllTextAsync(path, Encoding.UTF8);

    // Written beside the target and moved over it, so a failed write never leaves half a playlist behind.
    public async Task WriteAsync(string path, string content)
    {
        var temporary = path + ".tmp";
        await File.WriteAllTextAsync(temporary, content, Utf8WithMark).ConfigureAwait(false);
        File.Move(temporary, path, overwrite: true);
    }
}
