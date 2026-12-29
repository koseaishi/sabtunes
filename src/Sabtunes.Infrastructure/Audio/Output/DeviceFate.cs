namespace Sabtunes.Infrastructure.Audio.Output;

/// <summary>
/// What news about devices means for the one in use.
/// </summary>
internal enum DeviceFate
{
    /// <summary>It was about another device.</summary>
    Unaffected,

    /// <summary>Windows plays to another device now, and so should Sabtunes.</summary>
    Moved,

    /// <summary>The device is gone.</summary>
    Lost,
}
