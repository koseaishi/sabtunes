using Microsoft.Win32;
using Sabtunes.Core.Application.Languages;

namespace Sabtunes.App.Services;

/// <summary>
/// Folder picker using the Windows folder dialog.
/// </summary>
internal sealed class WpfFolderPicker : IFolderPicker
{
    public IReadOnlyList<string> PickFolders()
    {
        var dialog = new OpenFolderDialog
        {
            Title = Phrase.Of("Add music folders"),
            Multiselect = true,
        };

        return dialog.ShowDialog() == true ? dialog.FolderNames : [];
    }
}
