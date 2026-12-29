using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

internal static class TestViewMenu
{
    /// <summary>Makes a view menu whose settings are not stored.</summary>
    public static ViewMenuViewModel Create() => new(CreateViews());

    /// <summary>Makes views that are not stored.</summary>
    public static PageViewService CreateViews() => new(new UserSettingsService(new InMemoryUserSettingsStore()));
}
