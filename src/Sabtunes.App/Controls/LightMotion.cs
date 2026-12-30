using Sabtunes.Core.Domain;

namespace Sabtunes.App.Controls;

/// <summary>
/// How the lights behind the cover move in a mood.
/// </summary>
/// <param name="Speed">How fast they wander, in rounds a minute.</param>
/// <param name="Reach">How far from the middle they wander, as a share of the room.</param>
/// <param name="Beat">How much a strong sound makes them grow.</param>
/// <param name="Glow">How bright they are, up to 1.</param>
/// <param name="Attack">How quickly they follow the sound: the share of the way they go in a tenth of a second.</param>
internal readonly record struct LightMotion(double Speed, double Reach, double Beat, double Glow, double Attack)
{
    private static readonly LightMotion Usual = new(Speed: 1.2, Reach: 0.32, Beat: 0.35, Glow: 0.5, Attack: 0.6);

    private static readonly Dictionary<SongMood, LightMotion> ByMood = new()
    {
        [SongMood.Energetic] = new(Speed: 3, Reach: 0.4, Beat: 0.6, Glow: 0.65, Attack: 0.9),
        [SongMood.Happy] = new(Speed: 2, Reach: 0.38, Beat: 0.45, Glow: 0.6, Attack: 0.75),
        [SongMood.Chill] = new(Speed: 0.7, Reach: 0.3, Beat: 0.2, Glow: 0.45, Attack: 0.35),
        [SongMood.Melancholic] = new(Speed: 0.5, Reach: 0.24, Beat: 0.2, Glow: 0.35, Attack: 0.3),
        [SongMood.Dreamy] = new(Speed: 0.8, Reach: 0.45, Beat: 0.15, Glow: 0.5, Attack: 0.2),
        [SongMood.Dark] = new(Speed: 1, Reach: 0.26, Beat: 0.5, Glow: 0.3, Attack: 0.7),
    };

    /// <summary>Gets the motion for a mood.</summary>
    /// <param name="mood">The mood.</param>
    /// <returns>How the lights move.</returns>
    public static LightMotion Of(SongMood mood) => ByMood.GetValueOrDefault(mood, Usual);

    /// <summary>Goes part of the way to another motion, so a change of mood is not a jump.</summary>
    /// <param name="other">The other motion.</param>
    /// <param name="share">How much of the way, from 0 to 1.</param>
    /// <returns>The motion there.</returns>
    public LightMotion Towards(LightMotion other, double share) => new(
        Speed + ((other.Speed - Speed) * share),
        Reach + ((other.Reach - Reach) * share),
        Beat + ((other.Beat - Beat) * share),
        Glow + ((other.Glow - Glow) * share),
        Attack + ((other.Attack - Attack) * share));
}
