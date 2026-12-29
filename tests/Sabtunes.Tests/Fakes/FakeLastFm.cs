using Sabtunes.Core.Application.Scrobbling;

namespace Sabtunes.Tests.Fakes;

/// <summary>A Last.fm that remembers what it was sent, and the place its profile is kept.</summary>
internal sealed class FakeLastFm : ILastFmClient, ILastFmAccountStore
{
    public static readonly LastFmApp App = new("key", "secret");
    public static readonly LastFmAccount Account = new(App, "listener", "session", IsEnabled: true);

    /// <summary>Gets or sets what every request fails with.</summary>
    public LastFmException? Failure { get; set; }

    /// <summary>Gets or sets a value indicating whether sending plays never gets an answer.</summary>
    public bool IsHanging { get; set; }

    /// <summary>Gets or sets the song whose plays are not accepted.</summary>
    public string? RefusedTitle { get; set; }

    public LastFmApp? BuiltInApp { get; set; }

    public LastFmAccount? Saved { get; set; }

    public List<IReadOnlyList<Scrobble>> Batches { get; } = [];

    public List<string> NowPlaying { get; } = [];

    public LastFmAccount? Load() => Saved;

    public void Save(LastFmAccount? account) => Saved = account;

    public Task<string> GetTokenAsync(LastFmApp app, CancellationToken cancellationToken) => Answer("token");

    public Uri GetApprovalPage(LastFmApp app, string token) => new($"https://example.invalid/{app.ApiKey}/{token}");

    public Task<LastFmAccount> GetAccountAsync(LastFmApp app, string token, CancellationToken cancellationToken) =>
        Answer(Account with { App = app });

    public Task SetNowPlayingAsync(LastFmAccount account, Scrobble playing, CancellationToken cancellationToken)
    {
        NowPlaying.Add(playing.Title);
        return Answer(true);
    }

    public async Task<int> ScrobbleAsync(LastFmAccount account, IReadOnlyList<Scrobble> scrobbles, CancellationToken cancellationToken)
    {
        if (IsHanging)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        await Answer(true);
        if (scrobbles.Any(scrobble => scrobble.Title == RefusedTitle))
        {
            throw new LastFmException(LastFmProblem.InvalidPlay, "invalid");
        }

        Batches.Add(scrobbles);
        return 0;
    }

    private Task<T> Answer<T>(T value) => Failure is null ? Task.FromResult(value) : Task.FromException<T>(Failure);
}
