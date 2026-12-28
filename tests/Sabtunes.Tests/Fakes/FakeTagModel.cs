using Sabtunes.Core.Application.Tagging;

namespace Sabtunes.Tests.Fakes;

/// <summary>A model that gives every song the same scores.</summary>
internal sealed class FakeTagModel(params SongTag[] tags) : ITagModel
{
    public IReadOnlyList<SongTag> Tags => tags;

    /// <summary>Gets or sets the scores of the next songs.</summary>
    public float[] Scores { get; set; } = new float[tags.Length];

    /// <summary>Gets or sets whether scoring fails.</summary>
    public bool IsBroken { get; set; }

    /// <summary>Gets how often the memory was freed.</summary>
    public int UnloadCount { get; private set; }

    public float[] Score(float[] patches) => IsBroken ? throw new InvalidOperationException("Broken") : Scores;

    public void Unload() => UnloadCount++;
}
