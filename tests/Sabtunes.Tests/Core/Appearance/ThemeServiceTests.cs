using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core.Appearance;

public sealed class ThemeServiceTests
{
    private readonly InMemoryThemeStore _store = new();
    private readonly ManualTimeProvider _clock = new();
    private readonly ThemeService _service;
    private int _changes;

    public ThemeServiceTests()
    {
        _service = new ThemeService(_store, _clock, NullLogger<ThemeService>.Instance);
        _service.ThemeChanged += (_, _) => _changes++;
    }

    [Fact]
    public void Initialize_LoadsTheStoredActiveTheme()
    {
        _store.Active = new Theme("Stored").With(ThemeKeys.GridArtSize, "220");

        _service.Initialize();

        Assert.Equal("Stored", _service.Current.Name);
        Assert.Equal(220, _service.Current.GetNumber(ThemeKeys.GridArtSize));
        Assert.False(_service.CanUndo);
    }

    [Fact]
    public void Initialize_NothingStored_UsesDefault()
    {
        _service.Initialize();

        Assert.Same(Theme.Default, _service.Current);
    }

    [Fact]
    public void Set_ChangesTheThemeAndCanBeUndoneAndRedone()
    {
        _service.Initialize();

        _service.Set(ThemeKeys.GridArtSize, "200");
        Assert.Equal(200, _service.Current.GetNumber(ThemeKeys.GridArtSize));

        _service.Undo();
        Assert.Equal(Theme.Default.GetNumber(ThemeKeys.GridArtSize), _service.Current.GetNumber(ThemeKeys.GridArtSize));

        _service.Redo();
        Assert.Equal(200, _service.Current.GetNumber(ThemeKeys.GridArtSize));
    }

    [Fact]
    public void Set_SameValue_DoesNothing()
    {
        _service.Initialize();
        _changes = 0;

        _service.Set(ThemeKeys.GridArtSize, Theme.Default.GetValue(ThemeKeys.GridArtSize));

        Assert.Equal(0, _changes);
        Assert.False(_service.CanUndo);
    }

    [Fact]
    public void SetTogether_RepeatedQuickly_IsOneUndoStep()
    {
        _service.Initialize();

        _service.SetTogether((ThemeKeys.PlaylistPlaysWidth, "70"), (ThemeKeys.PlaylistLengthWidth, "80"));
        _service.SetTogether((ThemeKeys.PlaylistPlaysWidth, "75"), (ThemeKeys.PlaylistLengthWidth, "85"));
        Assert.Equal(75, _service.Current.GetNumber(ThemeKeys.PlaylistPlaysWidth));
        Assert.Equal(85, _service.Current.GetNumber(ThemeKeys.PlaylistLengthWidth));

        _service.Undo();
        Assert.True(_service.Current.HasSameValues(Theme.Default));
    }

    [Fact]
    public void SetTogether_OtherValues_IsAnotherUndoStep()
    {
        _service.Initialize();
        _service.SetTogether((ThemeKeys.PlaylistPlaysWidth, "70"), (ThemeKeys.PlaylistLengthWidth, "80"));

        _service.SetTogether((ThemeKeys.PlaylistAlbumShare, "50"), (ThemeKeys.PlaylistPlaysWidth, "90"));
        _service.Undo();

        Assert.Equal(70, _service.Current.GetNumber(ThemeKeys.PlaylistPlaysWidth));
    }

    [Fact]
    public void Reset_PutsTheDefaultBack()
    {
        _service.Initialize();
        _service.Set(ThemeKeys.AccentColor, "#123456");

        _service.Reset(ThemeKeys.AccentColor);

        Assert.Equal(ThemeCatalog.Get(ThemeKeys.AccentColor).DefaultValue, _service.Current.GetValue(ThemeKeys.AccentColor));
    }

    [Fact]
    public void SaveActive_WritesOnlyWhenSomethingChanged()
    {
        _service.Initialize();

        _service.SaveActive();
        Assert.Equal(0, _store.ActiveSaves);

        _service.Set(ThemeKeys.GridArtSize, "200");
        _service.SaveActive();
        _service.SaveActive();
        Assert.Equal(1, _store.ActiveSaves);
    }

    [Fact]
    public void SaveAs_StoresUnderTheNameAndKeepsUsingIt()
    {
        _service.Initialize();
        _service.Set(ThemeKeys.GridArtSize, "200");

        _service.SaveAs("Mine");

        Assert.Equal("Mine", _service.Current.Name);
        Assert.Equal(200, _service.PeekSaved("Mine")!.GetNumber(ThemeKeys.GridArtSize));
        Assert.Single(_service.GetSavedThemes());
    }

    [Fact]
    public void SaveAs_UndoGoesBackToTheOldName()
    {
        _service.Initialize();

        _service.SaveAs("Mine");
        _service.Undo();

        Assert.Equal(Theme.DefaultName, _service.Current.Name);
        Assert.NotNull(_service.PeekSaved("Mine"));
    }

    [Fact]
    public void OpenSaved_Missing_ReturnsFalseAndKeepsTheme()
    {
        _service.Initialize();

        Assert.False(_service.OpenSaved("Nope"));
        Assert.Same(Theme.Default, _service.Current);
    }

    [Fact]
    public void Import_UsesTheFileAsOneUndoStep()
    {
        _service.Initialize();
        _store.Files["x.json"] = new Theme("Shared").With(ThemeKeys.AccentColor, "#00FF00");

        Assert.True(_service.Import("x.json"));
        Assert.Equal("Shared", _service.Current.Name);

        _service.Undo();
        Assert.Same(Theme.Default, _service.Current);
    }

    [Fact]
    public void Import_NotATheme_ReturnsFalse()
    {
        _service.Initialize();

        Assert.False(_service.Import("missing.json"));
    }
}
