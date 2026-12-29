using System.Windows.Markup;

namespace Sabtunes.Setup;

/// <summary>
/// A text of the setup in the language it is shown in: <c>{setup:Phrase 'Only for me'}</c>.
/// </summary>
/// <param name="english">The text in English.</param>
[MarkupExtensionReturnType(typeof(string))]
public sealed class PhraseExtension(string english) : MarkupExtension
{
    /// <summary>Gets or sets the text in English.</summary>
    [ConstructorArgument("english")]
    public string English { get; set; } = english;

    public override object ProvideValue(IServiceProvider serviceProvider) => Phrase.Of(English);
}
