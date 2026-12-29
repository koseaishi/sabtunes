using System.Windows.Markup;

namespace Sabtunes.Plugins.Converter;

/// <summary>
/// A text of the plugin in XAML: <c>{local:Phrase 'Convert'}</c>.
/// </summary>
/// <param name="english">The text in English.</param>
[MarkupExtensionReturnType(typeof(string))]
public sealed class PhraseExtension(string english) : MarkupExtension
{
    /// <summary>Gets or sets the text in English.</summary>
    [ConstructorArgument("english")]
    public string English { get; set; } = english;

    public override object ProvideValue(IServiceProvider serviceProvider) => ConverterPhrase.Of(English);
}
