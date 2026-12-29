using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Scrobbling;
using Sabtunes.Infrastructure;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Infrastructure;

public sealed class ScrobbleStorageTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly StoragePaths _paths;
    private readonly ServiceProvider _services;

    public ScrobbleStorageTests()
    {
        _paths = new StoragePaths(_directory.Path);
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSabtunesInfrastructure(_paths);
        _services = services.BuildServiceProvider();
        _services.GetRequiredService<ILibraryRepository>().Initialize();
    }

    public void Dispose()
    {
        _services.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public void PendingScrobbles_AddedPlays_ComeBackOldestFirstUntilRemoved()
    {
        var pending = _services.GetRequiredService<IPendingScrobbles>();
        var first = new Scrobble("夏", "One", "Album", "AA", 3, TimeSpan.FromSeconds(200), new DateTime(2026, 1, 1, 2, 3, 4, DateTimeKind.Utc));
        pending.Add(first);
        pending.Add(first with { Title = "Two" });
        pending.Add(first with { Title = "Three" });

        var oldest = pending.GetOldest(2);
        Assert.Equal([first, first with { Title = "Two" }], oldest.Select(entry => entry.Scrobble));

        pending.Remove(oldest.Select(entry => entry.Id).ToList());
        Assert.Equal("Three", Assert.Single(pending.GetOldest(10)).Scrobble.Title);

        pending.Clear();
        Assert.Equal(0, pending.Count());
    }

    [Fact]
    public void AccountStore_SavedProfile_IsEncryptedAndCanBeForgotten()
    {
        var store = _services.GetRequiredService<ILastFmAccountStore>();
        Assert.Null(store.Load());

        store.Save(FakeLastFm.Account);

        Assert.Equal(FakeLastFm.Account, store.Load());
        Assert.DoesNotContain("listener", Encoding.UTF8.GetString(File.ReadAllBytes(_paths.LastFmAccountPath)), StringComparison.Ordinal);

        store.Save(null);
        Assert.Null(store.Load());
    }

    [Fact]
    public void AccountStore_FileFromBeforeTheLiveSwitch_LoadsAsNotLive()
    {
        var json = """{"App":{"ApiKey":"key","Secret":"secret"},"UserName":"listener","SessionKey":"session","IsEnabled":true}""";
        File.WriteAllBytes(
            _paths.LastFmAccountPath,
            ProtectedData.Protect(Encoding.UTF8.GetBytes(json), optionalEntropy: null, DataProtectionScope.CurrentUser));

        Assert.Equal(FakeLastFm.Account, _services.GetRequiredService<ILastFmAccountStore>().Load());
    }

    [Fact]
    public void AccountStore_DamagedFile_CountsAsNotConnected()
    {
        File.WriteAllText(_paths.LastFmAccountPath, "damaged");

        Assert.Null(_services.GetRequiredService<ILastFmAccountStore>().Load());
    }
}
