namespace Sabtunes.Plugins.Converter;

/// <summary>
/// A song could not be converted. The message is shown to the user.
/// </summary>
public sealed class ConversionException : Exception
{
    public ConversionException()
    {
    }

    public ConversionException(string message)
        : base(message)
    {
    }

    public ConversionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
