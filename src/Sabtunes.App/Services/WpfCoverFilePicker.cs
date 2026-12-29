using Microsoft.Win32;
using Sabtunes.Core.Application.Languages;

namespace Sabtunes.App.Services;

/// <summary>
/// Cover picker using the Windows open file dialog.
/// </summary>
internal sealed class WpfCoverFilePicker : ICoverFilePicker
{
    private const string ImageTypes = "*.jpg;*.jpeg;*.jfif;*.png;*.webp;*.bmp;*.gif;*.tif;*.tiff";

    public string? PickImage(string? startFolder)
    {
        var dialog = new OpenFileDialog
        {
            Title = Phrase.Of("Choose cover image"),
            Filter = $"{Phrase.Of("Images")}|{ImageTypes}|{Phrase.Of("All files")}|*.*",
            InitialDirectory = startFolder is not null && Directory.Exists(startFolder) ? startFolder : "",
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
