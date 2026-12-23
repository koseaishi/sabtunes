namespace Sabtunes.Core.Application.Library;

/// <summary>
/// Thrown when an audio file's tags cannot be read.
/// </summary>
public sealed class TagReadException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="TagReadException"/> class.</summary>
    public TagReadException()
    {
        Path = "";
    }

    /// <summary>Initializes a new instance of the <see cref="TagReadException"/> class.</summary>
    /// <param name="message">The error message.</param>
    public TagReadException(string message)
        : base(message)
    {
        Path = "";
    }

    /// <summary>Initializes a new instance of the <see cref="TagReadException"/> class.</summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The underlying error.</param>
    public TagReadException(string message, Exception innerException)
        : base(message, innerException)
    {
        Path = "";
    }

    /// <summary>Initializes a new instance of the <see cref="TagReadException"/> class.</summary>
    /// <param name="path">The file that could not be read.</param>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The underlying error.</param>
    public TagReadException(string path, string message, Exception innerException)
        : base(message, innerException)
    {
        Path = path;
    }

    /// <summary>Gets the file that could not be read.</summary>
    public string Path { get; }
}
