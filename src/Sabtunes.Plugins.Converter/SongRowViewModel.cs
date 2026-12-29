using CommunityToolkit.Mvvm.ComponentModel;

namespace Sabtunes.Plugins.Converter;

/// <summary>
/// A song on the list.
/// </summary>
/// <param name="song">The song.</param>
internal sealed partial class SongRowViewModel(SongToConvert song) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFinished))]
    [NotifyPropertyChangedFor(nameof(HasProblem))]
    private SongState _state;

    [ObservableProperty]
    private string _stateText = "";

    // The one that was run last; empty for a song that was not converted.
    [ObservableProperty]
    private string _command = "";

    public SongToConvert Song { get; } = song;

    public string FileName { get; } = Path.GetFileName(song.Path);

    public string FolderName { get; } = Path.GetDirectoryName(song.Name) ?? "";

    /// <summary>Gets whether there is a new file, so that the song need not be converted again.</summary>
    public bool IsFinished => State is SongState.Done or SongState.DoneWithProblem or SongState.WasThere;

    public bool HasProblem => State is SongState.Failed or SongState.DoneWithProblem;

    public void Show(SongState state, string text)
    {
        State = state;
        StateText = text;
        if (state == SongState.Waiting)
        {
            Command = "";
        }
    }
}
