using System.Windows.Markup;
using Sabtunes.Core.Application.Languages;

namespace Sabtunes.App.Views;

/// <summary>
/// A text of the app in the language it is shown in: <c>{views:Phrase 'Play next'}</c>.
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
