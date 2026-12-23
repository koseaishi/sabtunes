using Sabtunes.Core.Application.Artwork;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core;

public sealed class CoverChoiceServiceTests
{
    [Fact]
    public async Task Choose_StoresTheImageForEveryDiscFolder_AndRedoesTheThumbnail()
    {
        var repository = new InMemoryLibraryRepository();
        repository.AlbumTracks[7] = TestTracks.Many(@"C:\m\Album\CD1\01.flac", @"C:\m\Album\CD1\02.flac", @"C:\m\Album\CD2\01.flac");
        var store = new RecordingStore();

        await new CoverChoiceService(repository, store).ChooseAsync([7], @"C:\pics\front.png");

        Assert.Equal([@"C:\m\Album\CD1", @"C:\m\Album\CD2"], store.Set);
        Assert.Equal(@"C:\pics\front.png", store.Image);
        Assert.Equal([7L], repository.ArtworkReset);
    }

    [Fact]
    public async Task UseAutomatic_ClearsTheChoice()
    {
        var repository = new InMemoryLibraryRepository();
        repository.AlbumTracks[7] = TestTracks.Many(@"C:\m\Album\01.flac");
        var store = new RecordingStore();

        await new CoverChoiceService(repository, store).UseAutomaticAsync([7]);

        Assert.Equal([@"C:\m\Album"], store.Cleared);
        Assert.Equal([7L], repository.ArtworkReset);
    }

    private sealed class RecordingStore : ICoverOverrideStore
    {
        public List<string> Set { get; } = [];

        public List<string> Cleared { get; } = [];

        public string? Image { get; private set; }

        public string? Find(string folder) => null;

        void ICoverOverrideStore.Set(IReadOnlyCollection<string> folders, string imagePath)
        {
            Set.AddRange(folders);
            Image = imagePath;
        }

        public void Clear(IReadOnlyCollection<string> folders) => Cleared.AddRange(folders);
    }
}
