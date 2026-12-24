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
        var themes = CreateThemes();
        var layout = new PanelLayoutViewModel(themes);

        layout.ResizeQueue(queueHeight: 600, sharedHeight: 800);
        Assert.Equal(75, themes.Current.GetNumber(ThemeKeys.QueueShare));

        layout.ResizeQueue(queueHeight: 200, sharedHeight: 800);
        Assert.Equal(25, themes.Current.GetNumber(ThemeKeys.QueueShare));
    }

    [Fact]
    public void FoldRightPanel_ComesBackWithTheSameWidth()
    {
        var themes = CreateThemes();
        var layout = new PanelLayoutViewModel(themes);
        themes.Set(ThemeKeys.RightPanelWidth, "500");

        layout.FoldRightPanel();
        Assert.False(themes.Current.GetToggle(ThemeKeys.ShowRightPanel));

        layout.UnfoldRightPanelCommand.Execute(null);
        Assert.True(themes.Current.GetToggle(ThemeKeys.ShowRightPanel));
        Assert.Equal(500, themes.Current.GetNumber(ThemeKeys.RightPanelWidth));
    }

    [Fact]
    public void DraggingFarPastTheNarrowest_FoldsAndKeepsTheWidthFromBeforeTheDrag()
    {
        const double FarPast = 150;
        var themes = CreateThemes();
        var layout = new PanelLayoutViewModel(themes);
        themes.Set(ThemeKeys.RightPanelWidth, "500");

        layout.BeginRightPanelResize();
        Assert.False(layout.IsDraggedToFold(FarPast));

        layout.ResizeRightPanel(-1000);
        Assert.False(layout.IsDraggedToFold(20));
        Assert.True(layout.IsDraggedToFold(FarPast));
        var preview = layout.PreviewFoldAfterDrag();
        layout.FoldRightPanelAfterDrag();
        Assert.Equal(themes.Current.Values, preview.Values);

        Assert.False(themes.Current.GetToggle(ThemeKeys.ShowRightPanel));
        Assert.Equal(500, themes.Current.GetNumber(ThemeKeys.RightPanelWidth));
    }

    private static ThemeService CreateThemes()
    {
        var themes = new ThemeService(new InMemoryThemeStore(), TimeProvider.System, NullLogger<ThemeService>.Instance);
        themes.Initialize();
        return themes;
    }
}
