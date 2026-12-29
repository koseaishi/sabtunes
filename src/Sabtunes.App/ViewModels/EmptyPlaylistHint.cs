using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// What an open playlist says while it has no songs.
/// </summary>
internal static class EmptyPlaylistHint
{
    public static string For(Playlist? playlist) => playlist switch
    {
        { Rule.Mood: SongMood.Any } => "No songs match this rule yet.",
        { IsAuto: true } =>
            "No songs match this rule yet. Sabtunes is still finding out what your music sounds like, which takes a while the first time.",
        _ => "Drag albums or songs here, or right-click them and pick Add to playlist.",
    };
}
