using System.Diagnostics;
using Microsoft.Win32;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Infrastructure;

namespace Sabtunes.App.Services;

/// <summary>
/// Theme file dialogs using the standard Windows dialogs.
/// </summary>
internal sealed class WpfThemeFiles : IThemeFiles
{
    private const string Extension = ".json";

    private readonly StoragePaths _paths;

    public WpfThemeFiles(StoragePaths paths)
    {
        _paths = paths;
    }

    private static string Filter => $"{Phrase.Of("Sabtunes theme")} (*.json)|*.json|{Phrase.Of("All files")} (*.*)|*.*";

    public string? PickFileToImport()
    {
        var dialog = new OpenFileDialog { Filter = Filter, Title = Phrase.Of("Import a theme") };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? PickExportPath(string suggestedName)
    {
        var dialog = new SaveFileDialog
        {
            Filter = Filter,
            DefaultExt = Extension,
            FileName = suggestedName + Extension,
            Title = Phrase.Of("Export the theme"),
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public void OpenThemesFolder()
    {
        Directory.CreateDirectory(_paths.ThemesRoot);
        Process.Start(new ProcessStartInfo { FileName = _paths.ThemesRoot, UseShellExecute = true })?.Dispose();
    }
}
