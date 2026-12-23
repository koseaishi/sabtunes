namespace Sabtunes.App.Services;

/// <summary>
/// Asks the user for an image to use as an album's cover.
/// </summary>
public interface ICoverFilePicker
{
    /// <summary>Shows an image file picker.</summary>
    /// <param name="startFolder">The folder to open in, such as the album's; may be <see langword="null"/>.</param>
    /// <returns>The chosen image, or <see langword="null"/> when cancelled.</returns>
    string? PickImage(string? startFolder);
}
