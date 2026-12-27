using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Sabtunes.Plugins.CoverSearch;

/// <summary>
/// One cover to choose from; its picture arrives after its name.
/// </summary>
public sealed partial class CoverTileViewModel : ObservableObject
{
    [ObservableProperty]
    private ImageSource? _preview;

    // Such as "1200 × 1200": the picture that would be saved, not the preview. Empty until it is known.
    [ObservableProperty]
    private string _resolution = "";

    public CoverTileViewModel(FoundCover cover)
    {
        ArgumentNullException.ThrowIfNull(cover);

        Cover = cover;
        Details = cover.Year.Length > 0 ? $"{cover.Artist} · {cover.Year}" : cover.Artist;
    }

    public FoundCover Cover { get; }

    public string Title => Cover.Title;

    public string Details { get; }
}
