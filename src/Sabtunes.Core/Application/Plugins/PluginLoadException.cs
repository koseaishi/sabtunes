namespace Sabtunes.Core.Application.Plugins;

/// <summary>
/// A plugin's files are not what a plugin needs. The message is shown to the user.
/// </summary>
public sealed class PluginLoadException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="PluginLoadException"/> class.</summary>
    public PluginLoadException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="PluginLoadException"/> class.</summary>
    /// <param name="message">What is wrong.</param>
    public PluginLoadException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="PluginLoadException"/> class.</summary>
    /// <param name="message">What is wrong.</param>
    /// <param name="innerException">The cause.</param>
    public PluginLoadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
