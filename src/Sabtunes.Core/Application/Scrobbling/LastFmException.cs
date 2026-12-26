namespace Sabtunes.Core.Application.Scrobbling;

/// <summary>
/// Thrown when a Last.fm request failed. The message is meant for the user.
/// </summary>
public sealed class LastFmException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="LastFmException"/> class.</summary>
    public LastFmException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="LastFmException"/> class.</summary>
    /// <param name="message">What went wrong.</param>
    public LastFmException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="LastFmException"/> class.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The cause.</param>
    public LastFmException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="LastFmException"/> class.</summary>
    /// <param name="problem">What to do about it.</param>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The cause, if there is one.</param>
    public LastFmException(LastFmProblem problem, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Problem = problem;
    }

    /// <summary>Gets what to do about it.</summary>
    public LastFmProblem Problem { get; }
}
