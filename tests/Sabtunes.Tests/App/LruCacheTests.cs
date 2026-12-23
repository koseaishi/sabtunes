using Sabtunes.App.Services;

namespace Sabtunes.Tests.App;

public sealed class LruCacheTests
{
    [Fact]
    public void Add_OverCapacity_EvictsLeastRecentlyUsed()
    {
        var cache = new LruCache<string, int>(capacity: 2);
        cache.Add("a", 1);
        cache.Add("b", 2);
        cache.TryGet("a", out _);

        cache.Add("c", 3);

        Assert.True(cache.TryGet("a", out _));
        Assert.False(cache.TryGet("b", out _));
        Assert.True(cache.TryGet("c", out _));
    }

    [Fact]
    public void Add_ExistingKey_ReplacesValueWithoutGrowing()
    {
        var cache = new LruCache<string, int>(capacity: 2);
        cache.Add("a", 1);

        cache.Add("a", 2);

        Assert.Equal(1, cache.Count);
        Assert.True(cache.TryGet("a", out var value));
        Assert.Equal(2, value);
    }

    [Fact]
    public void Clear_RemovesEverything()
    {
        var cache = new LruCache<string, int>(capacity: 2);
        cache.Add("a", 1);

        cache.Clear();

        Assert.Equal(0, cache.Count);
        Assert.False(cache.TryGet("a", out _));
    }
}
