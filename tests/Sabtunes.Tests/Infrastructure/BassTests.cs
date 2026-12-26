namespace Sabtunes.Tests.Infrastructure;

/// <summary>
/// Tests that play through real BASS, one class at a time: BASS exists once per process, so disposing one engine
/// ends playback in every other.
/// </summary>
[CollectionDefinition(Name)]
public sealed class BassTests
{
    public const string Name = "BASS";
}
