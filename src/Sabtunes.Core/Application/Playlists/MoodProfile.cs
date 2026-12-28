using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// What songs of a mood are like. Each value is a place among all songs of the library, from 0 for the lowest to 1 for the
/// highest; <see langword="null"/> where it does not matter.
/// </summary>
/// <param name="Energy">How loud and busy they are.</param>
/// <param name="Brightness">How much they sound like a major key.</param>
/// <param name="Pulse">How strong their beat is.</param>
/// <param name="Families">The kinds of music that often have this mood.</param>
internal sealed record MoodProfile(double? Energy, double? Brightness, double? Pulse, IReadOnlySet<GenreFamily> Families)
{
    private static readonly Dictionary<SongMood, MoodProfile> All = new()
    {
        [SongMood.Energetic] = Create(1, null, 0.85, GenreFamily.Metal, GenreFamily.Punk, GenreFamily.Dance),
        [SongMood.Happy] = Create(0.7, 1, null, GenreFamily.Pop),
        [SongMood.Chill] = CreateCalm(0.2, 0.75, null, GenreFamily.LoFi, GenreFamily.Ambient, GenreFamily.Jazz, GenreFamily.Folk),
        [SongMood.Melancholic] = CreateCalm(0.2, 0.05, null, GenreFamily.Folk, GenreFamily.Classical, GenreFamily.Ambient),
        [SongMood.Dreamy] = CreateCalm(0.4, null, 0.05, GenreFamily.Shoegaze, GenreFamily.Ambient),
        [SongMood.Dark] = Create(0.8, 0, null, GenreFamily.Metal),
    };

    /// <summary>
    /// Gets a value indicating whether harsh songs never have this mood. Noise can be quiet and has no key, so the other values
    /// do not keep it out.
    /// </summary>
    public bool IsCalm { get; private init; }

    /// <summary>Gets what songs of a mood are like.</summary>
    /// <param name="mood">The mood; not <see cref="SongMood.Any"/>.</param>
    /// <returns>Its profile.</returns>
    public static MoodProfile Of(SongMood mood) => All[mood];

    private static MoodProfile CreateCalm(double? energy, double? brightness, double? pulse, params GenreFamily[] families) =>
        Create(energy, brightness, pulse, families) with { IsCalm = true };

    private static MoodProfile Create(double? energy, double? brightness, double? pulse, params GenreFamily[] families) =>
        new(energy, brightness, pulse, families.ToHashSet());
}
