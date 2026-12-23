using Microsoft.Win32;

namespace Sabtunes.App.Services;

/// <summary>
/// Folder picker using the Windows folder dialog.
/// </summary>
internal sealed class WpfFolderPicker : IFolderPicker
{
    private const string DialogTitle = "Add music folders";

    public IReadOnlyList<string> PickFolders()
    {
        var dialog = new OpenFolderDialog
        {
            Title = DialogTitle,
            Multiselect = true,
        };

        return dialog.ShowDialog() == true ? dialog.FolderNames : [];
    }
}
