namespace Sabtunes.Core.Application.Tags;

/// <summary>
/// Thrown when a file's tags could not be changed. The message is meant for the user.
/// </summary>
public sealed class TagWriteException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="TagWriteException"/> class.</summary>
    public TagWriteException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TagWriteException"/> class.</summary>
    /// <param name="message">Why the file could not be changed.</param>
    public TagWriteException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TagWriteException"/> class.</summary>
    /// <param name="message">Why the file could not be changed.</param>
    /// <param name="innerException">The cause.</param>
    public TagWriteException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
