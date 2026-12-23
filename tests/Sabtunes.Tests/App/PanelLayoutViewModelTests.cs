using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.ViewModels;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

public sealed class PanelLayoutViewModelTests
{
    [Fact]
    public void ResizeQueue_StoresTheHeightAsAShareWhateverItWasBefore()
    {
        var themes = new ThemeService(new InMemoryThemeStore(), TimeProvider.System, NullLogger<ThemeService>.Instance);
        themes.Initialize();
        var layout = new PanelLayoutViewModel(themes);

        layout.ResizeQueue(queueHeight: 600, sharedHeight: 800);
        Assert.Equal(75, themes.Current.GetNumber(ThemeKeys.QueueShare));

        layout.ResizeQueue(queueHeight: 200, sharedHeight: 800);
        Assert.Equal(25, themes.Current.GetNumber(ThemeKeys.QueueShare));
    }
}
