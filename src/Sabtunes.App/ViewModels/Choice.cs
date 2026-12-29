using Sabtunes.Core.Application.Languages;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// One option of a drop-down.
/// </summary>
/// <typeparam name="T">The option's value.</typeparam>
/// <param name="English">The text shown, in English.</param>
/// <param name="Value">The value.</param>
public sealed record Choice<T>(string English, T Value)
{
    /// <summary>Gets the text shown.</summary>
    public string Label => Phrase.Of(English);
}
