using System.Globalization;
using System.Runtime.CompilerServices;
using Sabtunes.Core.Application.Languages;

namespace Sabtunes.Tests;

/// <summary>
/// The tests read English texts, whatever language Windows has.
/// </summary>
internal static class TestCulture
{
    [ModuleInitializer]
    internal static void Initialize() => CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo(AppLanguage.English.Code);
}
