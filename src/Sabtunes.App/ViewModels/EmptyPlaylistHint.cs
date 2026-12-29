using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// What an open playlist says while it has no songs.
/// </summary>
internal static class EmptyPlaylistHint
{
    public static string For(Playlist? playlist) => playlist switch
    {
        { Rule.Mood: SongMood.Any } => Phrase.Of("No songs match this rule yet."),
        { IsAuto: true } => Phrase.Of(
            "No songs match this rule yet. Moods are found by listening to your songs, which you can turn on in the settings and which takes a while."),
        _ => Phrase.Of("Drag albums or songs here, or right-click them and pick Add to playlist."),
    };
}
