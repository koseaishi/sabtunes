using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Infrastructure;
using Sabtunes.Infrastructure.Appearance;

namespace Sabtunes.Tests.Infrastructure;

public sealed class JsonThemeStoreTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly JsonThemeStore _store;

    public JsonThemeStoreTests()
    {
        _store = new JsonThemeStore(new StoragePaths(_directory.Path), NullLogger<JsonThemeStore>.Instance);
    }

    public void Dispose() => _directory.Dispose();

    private List<string> SavedNames() => _store.LoadAllSaved().Select(theme => theme.Name).ToList();

    [Fact]
    public void Active_RoundTrips()
    {
        var theme = new Theme("Live").With(ThemeKeys.AccentColor, "#80112233").With(ThemeKeys.BaseFontSize, "14.5");

        _store.SaveActive(theme);
        var loaded = _store.LoadActive();

        Assert.NotNull(loaded);
        Assert.Equal("Live", loaded.Name);
        Assert.True(loaded.HasSameValues(theme));
    }

    [Fact]
    public void LoadActive_NoFile_ReturnsNull() => Assert.Null(_store.LoadActive());

    [Fact]
    public void Saved_ListLoadAndDelete()
    {
        _store.Save(new Theme("Zebra"));
        _store.Save(new Theme("apple").With(ThemeKeys.GridArtSize, "200"));

        Assert.Equal(["apple", "Zebra"], SavedNames());
        Assert.Equal(200, _store.LoadSaved("APPLE")!.GetNumber(ThemeKeys.GridArtSize));

        _store.Delete("zebra");
        Assert.Equal(["apple"], SavedNames());
    }

    [Fact]
    public void Save_SameNameDifferentCase_ReplacesInsteadOfDuplicating()
    {
        _store.Save(new Theme("Mine"));
        _store.Save(new Theme("MINE").With(ThemeKeys.GridArtSize, "250"));

        Assert.Single(SavedNames());
        Assert.Equal(250, _store.LoadSaved("mine")!.GetNumber(ThemeKeys.GridArtSize));
    }

    [Fact]
    public void Save_NameWithInvalidFileCharacters_StillWorks()
    {
        _store.Save(new Theme("Night: blue/black?"));

        Assert.Equal(["Night: blue/black?"], SavedNames());
    }

    [Fact]
    public void ReadFile_NotATheme_ReturnsNull()
    {
        var path = Path.Join(_directory.Path, "other.json");
        File.WriteAllText(path, """{ "something": "else" }""");
        var broken = Path.Join(_directory.Path, "broken.json");
        File.WriteAllText(broken, "{ not json");

        Assert.Null(_store.ReadFile(path));
        Assert.Null(_store.ReadFile(broken));
    }

    [Fact]
    public void ReadFile_HandWrittenPartialTheme_FillsTheRestWithDefaults()
    {
        var path = Path.Join(_directory.Path, "partial.json");
        File.WriteAllText(path, """
            { "format": "sabtunes-theme", "version": 1, "name": "Tiny",
              "values": { "color.accent": "rgb(1, 2, 3)", "grid.artSize": "9999" } }
            """);

        var theme = _store.ReadFile(path);

        Assert.NotNull(theme);
        Assert.Equal("#010203", theme.GetValue(ThemeKeys.AccentColor));
        Assert.Equal(400, theme.GetNumber(ThemeKeys.GridArtSize));
        Assert.Equal(ThemeCatalog.Get(ThemeKeys.WindowColor).DefaultValue, theme.GetValue(ThemeKeys.WindowColor));
    }
}
