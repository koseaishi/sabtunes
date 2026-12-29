using Sabtunes.Core.Application.Settings;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core;

/// <summary>
/// When the window of the first start is shown.
/// </summary>
public sealed class WelcomeServiceTests
{
    private readonly InMemoryUserSettingsStore _store = new();

    [Fact]
    public void IsDue_NothingChosenYet_IsTrue() => Assert.True(Create(id: "").IsDue);

    [Theory]
    [InlineData("", false)]
    [InlineData("first", false)]
    [InlineData("second", true)]
    public async Task IsDue_AfterTheFirstInstallation_OnlyForAnother(string id, bool isDue)
    {
        _store.Stored = new UserSettings { Preferences = new Preferences() };
        await Create("first").FinishAsync();

        Assert.Equal(isDue, Create(id).IsDue);
    }

    [Fact]
    public async Task IsDue_TwoInstallations_EachGreetsOnce()
    {
        _store.Stored = new UserSettings { Preferences = new Preferences() };
        await Create("first").FinishAsync();
        await Create("second").FinishAsync();

        Assert.False(Create("first").IsDue);
        Assert.False(Create("second").IsDue);
    }

    private WelcomeService Create(string id)
    {
        var settings = new UserSettingsService(_store);
        return new WelcomeService(settings, new PreferencesService(settings), new KnownInstallation(id));
    }

    private sealed record KnownInstallation(string Id) : IInstallation;
}
