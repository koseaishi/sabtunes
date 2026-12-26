using Sabtunes.Core.Application.Hotkeys;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.Tests.Core.Hotkeys;

public sealed class HotkeyServiceTests
{
    private static readonly HotkeySlot Next = new(HotkeyAction.NextTrack, HotkeyScope.InApp);
    private static readonly HotkeySlot Mute = new(HotkeyAction.Mute, HotkeyScope.InApp);
    private static readonly HotkeySlot MuteAnywhere = new(HotkeyAction.Mute, HotkeyScope.Anywhere);

    private readonly MemoryStore _store = new();

    [Fact]
    public void Catalog_ListsEveryActionOnce_WithoutClashes()
    {
        var keys = HotkeyCatalog.All.SelectMany(definition => new[] { definition.InApp, definition.Anywhere }).OfType<KeyChord>().ToList();

        Assert.Equal(Enum.GetValues<HotkeyAction>().Order(), HotkeyCatalog.All.Select(definition => definition.Action).Order());
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.All(HotkeyCatalog.All, definition => Assert.True(definition.Anywhere?.IsUsableAnywhere ?? true));
    }

    [Fact]
    public async Task AssignAsync_NewKeys_WorkAndSurviveARestart()
    {
        var hotkeys = Create();

        await hotkeys.AssignAsync(Next, Keys("Ctrl+N"));

        Assert.Equal(HotkeyAction.NextTrack, hotkeys.Find(HotkeyScope.InApp, Keys("Ctrl+N")));
        Assert.Null(hotkeys.Find(HotkeyScope.InApp, Keys("Ctrl+Right")));
        Assert.Equal(Keys("Ctrl+N"), Create().Get(Next));
    }

    [Fact]
    public async Task AssignAsync_KeysOfAnotherAction_AreTakenFromIt()
    {
        var hotkeys = Create();

        await hotkeys.AssignAsync(Next, Keys("Ctrl+M"));

        Assert.Null(hotkeys.Get(Mute));
        Assert.Equal(HotkeyAction.NextTrack, hotkeys.Find(HotkeyScope.InApp, Keys("Ctrl+M")));
        Assert.Null(Create().Get(Mute));
    }

    [Fact]
    public async Task AssignAsync_NoKeys_StaysEmptyAfterARestart()
    {
        await Create().AssignAsync(Next, null);

        Assert.Null(Create().Get(Next));
    }

    [Fact]
    public async Task AssignAsync_LetterAnywhere_IsRefused() =>
        await Assert.ThrowsAsync<ArgumentException>(() => Create().AssignAsync(MuteAnywhere, Keys("M")));

    [Fact]
    public async Task ResetAsync_KeysMeanwhileUsedElsewhere_TakesThemBack()
    {
        var hotkeys = Create();
        await hotkeys.AssignAsync(Next, Keys("Ctrl+M"));

        await hotkeys.ResetAsync(Mute);

        Assert.Equal(Keys("Ctrl+M"), hotkeys.Get(Mute));
        Assert.Null(hotkeys.Get(Next));
    }

    [Fact]
    public async Task ResetAllAsync_AfterChanges_SavesNothing()
    {
        var hotkeys = Create();
        await hotkeys.AssignAsync(Next, Keys("Ctrl+M"));

        await hotkeys.ResetAllAsync();

        Assert.False(hotkeys.IsChanged(Next));
        Assert.False(hotkeys.IsChanged(Mute));
        Assert.Empty(_store.Stored.Hotkeys);
    }

    [Fact]
    public void Get_SavedKeysClashWithADefault_TheSavedOnesWin()
    {
        _store.Stored = new UserSettings { Hotkeys = new Dictionary<string, string> { ["Mute.InApp"] = "Ctrl+Right", ["Gone.InApp"] = "Ctrl+G" } };

        var hotkeys = Create();

        Assert.Equal(Keys("Ctrl+Right"), hotkeys.Get(Mute));
        Assert.Null(hotkeys.Get(Next));
    }

    private static KeyChord Keys(string text) => KeyChord.Parse(text)!;

    private HotkeyService Create() => new(new UserSettingsService(_store));

    private sealed class MemoryStore : IUserSettingsStore
    {
        public UserSettings Stored { get; set; } = new();

        public UserSettings Load() => Stored;

        public void Save(UserSettings settings) => Stored = settings;
    }
}
