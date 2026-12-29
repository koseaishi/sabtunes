using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The formats to choose from where albums or songs are picked by format.
/// </summary>
public static class FormatChoices
{
    /// <summary>Gets every choice, starting with any format.</summary>
    public static IReadOnlyList<Choice<AudioFormats>> All { get; } =
    [
        new("Any format", AudioFormats.None),
        new("Lossless", AudioFormats.Lossless),
        new("Lossy", AudioFormats.Lossy),
        .. AudioFormatNames.All.Select(name => new Choice<AudioFormats>(name.English, name.Format)),
    ];
}
