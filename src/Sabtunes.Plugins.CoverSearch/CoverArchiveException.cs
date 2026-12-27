namespace Sabtunes.Plugins.CoverSearch;

/// <summary>
/// The archive did not give a usable answer.
/// </summary>
public sealed class CoverArchiveException : Exception
{
    public CoverArchiveException()
    {
    }

    public CoverArchiveException(string message)
        : base(message)
    {
    }

    public CoverArchiveException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
