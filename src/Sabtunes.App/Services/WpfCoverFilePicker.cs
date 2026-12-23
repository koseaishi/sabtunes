using Microsoft.Win32;

namespace Sabtunes.App.Services;

/// <summary>
/// Cover picker using the Windows open file dialog.
/// </summary>
internal sealed class WpfCoverFilePicker : ICoverFilePicker
{
    private const string DialogTitle = "Choose cover image";
    private const string ImageFilter =
        "Images|*.jpg;*.jpeg;*.jfif;*.png;*.webp;*.bmp;*.gif;*.tif;*.tiff|All files|*.*";

    public string? PickImage(string? startFolder)
    {
        var dialog = new OpenFileDialog
        {
            Title = DialogTitle,
            Filter = ImageFilter,
            InitialDirectory = startFolder is not null && Directory.Exists(startFolder) ? startFolder : "",
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
