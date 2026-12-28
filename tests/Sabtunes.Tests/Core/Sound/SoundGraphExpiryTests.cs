using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core.Sound;

public sealed class SoundGraphExpiryTests : IDisposable
{
    private readonly FakeSoundGraphStore _store = new();
    private readonly ManualTimeProvider _time = new();
    private readonly SoundGraphExpiry _expiry;

    public SoundGraphExpiryTests() => _expiry = new SoundGraphExpiry(_store, _time, NullLogger<SoundGraphExpiry>.Instance);

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    public void Dispose() => _expiry.Dispose();

    [Fact]
    public void DeleteExpired_FirstTime_DeletesWhatIsUnusedForAYear()
    {
        _expiry.DeleteExpired(CancellationToken.None);

        Assert.Equal([Now.AddYears(-1)], _store.CleanUps);
    }

    [Fact]
    public async Task Start_AppClosedRightAway_EndsWithoutLooking()
    {
        var cleanUp = _expiry.StartAsync();
        _expiry.Dispose();

        await cleanUp.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Empty(_store.CleanUps);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(29, 0)]
    [InlineData(30, 1)]
    [InlineData(-5, 1)]
    public void DeleteExpired_SomeDaysAfterTheLastTime_OnlyLooksOnceAMonth(int daysSince, int expected)
    {
        _store.LastCleanUp = Now.AddDays(-daysSince);

        _expiry.DeleteExpired(CancellationToken.None);

        Assert.Equal(expected, _store.CleanUps.Count);
    }
}
