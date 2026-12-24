using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.App.Messages;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Artwork;

namespace Sabtunes.Tests.App;

[Collection(WpfApplicationTests.Name)]
public sealed class CoverImageLoaderTests(WpfApplicationFixture wpf)
{
    [Fact]
    public Task LoadAsync_AskedTwiceAtOnce_ReadsTheCoverOnce() => wpf.RunAsync(async () =>
    {
        using var reader = new SlowReader();
        var loader = new CoverImageLoader(reader, new WeakReferenceMessenger(), NullLogger<CoverImageLoader>.Instance);

        var panel = loader.LoadAsync("a");
        var bar = loader.LoadAsync("a");
        reader.Gate.Set();
        await Task.WhenAll(panel, bar);
        Assert.Equal(1, reader.ReadCount);

        await loader.LoadAsync("a");
        Assert.Equal(2, reader.ReadCount);
    });

    [Fact]
    public Task LoadAsync_CoverChosenMeanwhile_ReadsItAgain() => wpf.RunAsync(async () =>
    {
        using var reader = new SlowReader();
        var messenger = new WeakReferenceMessenger();
        var loader = new CoverImageLoader(reader, messenger, NullLogger<CoverImageLoader>.Instance);

        var stale = loader.LoadAsync("a");
        messenger.Send(new CoverChosenMessage());
        var fresh = loader.LoadAsync("a");
        reader.Gate.Set();
        await Task.WhenAll(stale, fresh);

        Assert.Equal(2, reader.ReadCount);
    });

    // Finds no cover, so nothing is cached and every load really reads.
    private sealed class SlowReader : IArtworkReader, IDisposable
    {
        private int _readCount;

        public ManualResetEventSlim Gate { get; } = new();

        public int ReadCount => Volatile.Read(ref _readCount);

        public byte[]? ReadCover(string trackPath)
        {
            Interlocked.Increment(ref _readCount);
            Gate.Wait(TimeSpan.FromSeconds(5));
            return null;
        }

        public void Dispose() => Gate.Dispose();
    }
}
