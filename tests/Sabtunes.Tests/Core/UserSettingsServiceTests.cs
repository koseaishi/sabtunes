using Sabtunes.Core.Application.Settings;

namespace Sabtunes.Tests.Core;

public sealed class UserSettingsServiceTests
{
    [Fact]
    public void Update_SavesAndKeepsOtherValues()
    {
        var store = new MemoryStore { Stored = new UserSettings { MusicFolders = [@"D:\Music"] } };
        var service = new UserSettingsService(store);

        service.Update(settings => settings with { Volume = 0.4 });
        service.Update(settings => settings with { Window = new WindowPlacement(10, 20, 1300, 800, IsMaximized: true) });

        Assert.Equal([@"D:\Music"], store.Stored.MusicFolders);
        Assert.Equal(0.4, store.Stored.Volume);
        Assert.True(store.Stored.Window!.IsMaximized);
        Assert.Equal(1, store.Loads);
    }

    private sealed class MemoryStore : IUserSettingsStore
    {
        public UserSettings Stored { get; set; } = new();

        public int Loads { get; private set; }

        public UserSettings Load()
        {
            Loads++;
            return Stored;
        }

        public void Save(UserSettings settings) => Stored = settings;
    }
}
