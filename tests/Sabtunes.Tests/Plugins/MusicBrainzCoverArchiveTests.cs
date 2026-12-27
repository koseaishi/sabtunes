using System.Net;
using System.Net.Http;
using Sabtunes.Plugins.CoverSearch;

namespace Sabtunes.Tests.Plugins;

public sealed class MusicBrainzCoverArchiveTests : IDisposable
{
    // The parts of a real answer that are used, among others that are not.
    private const string TwoReleases = """
        {"count":2,"release-groups":[
          {"id":"e75c0549-ad55-39e3-8025-c72c5d4a3c5d","score":100,"title":"Kid A","first-release-date":"2000-08-03",
           "artist-credit":[{"name":"Radiohead","artist":{"name":"Radiohead"}}]},
          {"id":"b1392450-e666-3926-a536-22c65f834433","score":60,"title":"Split",
           "artist-credit":[{"name":"One","joinphrase":" feat. "},{"name":"Two"}]}]}
        """;

    private const string NoReleases = """{"count":0,"release-groups":[]}""";

    private readonly ScriptedHandler _web = new();
    private readonly MusicBrainzCoverArchive _archive;

    public MusicBrainzCoverArchiveTests()
    {
        _archive = new MusicBrainzCoverArchive(_web, pause: TimeSpan.Zero);
    }

    public void Dispose()
    {
        _archive.Dispose();
        _web.Dispose();
    }

    [Fact]
    public async Task SearchAsync_ReadsReleases()
    {
        _web.Answer(HttpStatusCode.OK, TwoReleases);

        var found = await _archive.SearchAsync("Radiohead", "Kid A", CancellationToken.None);

        Assert.Equal(new FoundCover(new Guid("e75c0549-ad55-39e3-8025-c72c5d4a3c5d"), "Kid A", "Radiohead", "2000"), found[0]);
        Assert.Equal("One feat. Two", found[1].Artist);
        Assert.Equal("", found[1].Year);
        Assert.Contains("query=releasegroup:\"Kid A\" AND artist:\"Radiohead\"", Assert.Single(_web.Requests), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SearchAsync_QuotesInTheTitle_StayPartOfTheTitle()
    {
        _web.Answer(HttpStatusCode.OK, TwoReleases);

        await _archive.SearchAsync("", "\"Heroes\" \\", CancellationToken.None);

        Assert.Contains(@"query=releasegroup:""\""Heroes\"" \\""", Assert.Single(_web.Requests), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SearchAsync_NothingExact_LooksForTheWords()
    {
        _web.Answer(HttpStatusCode.OK, NoReleases);
        _web.Answer(HttpStatusCode.OK, TwoReleases);

        var found = await _archive.SearchAsync("Radiohead", "Kid A (Remastered) [Disc 1]", CancellationToken.None);

        Assert.Equal(2, found.Count);
        Assert.EndsWith("query=kid a remastered disc 1 radiohead", _web.Requests[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task SearchAsync_SaysWhichAppAsksAndWhereItIsFrom()
    {
        _web.Answer(HttpStatusCode.OK, TwoReleases);

        await _archive.SearchAsync("Radiohead", "Kid A", CancellationToken.None);

        Assert.StartsWith("Sabtunes/", _web.LastUserAgent, StringComparison.Ordinal);
        Assert.Contains("https://github.com/", _web.LastUserAgent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SearchAsync_NothingTyped_AsksNobody()
    {
        Assert.Empty(await _archive.SearchAsync(" ", "", CancellationToken.None));
        Assert.Empty(_web.Requests);
    }

    [Fact]
    public async Task SearchAsync_BusyAtFirst_TriesAgain()
    {
        _web.Answer(HttpStatusCode.ServiceUnavailable, "");
        _web.Answer(HttpStatusCode.ServiceUnavailable, "");
        _web.Answer(HttpStatusCode.OK, TwoReleases);

        Assert.Equal(2, (await _archive.SearchAsync("a", "b", CancellationToken.None)).Count);
    }

    [Fact]
    public async Task SearchAsync_AlwaysBusy_GivesUp()
    {
        await Assert.ThrowsAsync<CoverArchiveException>(() => _archive.SearchAsync("a", "b", CancellationToken.None));

        Assert.Equal(4, _web.Requests.Count);
    }

    [Theory]
    [InlineData("<html>")]
    [InlineData("{}")]
    [InlineData("""{"release-groups":[{"id":"x"}]}""")]
    public async Task SearchAsync_StrangeAnswer_IsAProblemItKnows(string answer)
    {
        _web.Answer(HttpStatusCode.OK, answer);

        await Assert.ThrowsAsync<CoverArchiveException>(() => _archive.SearchAsync("a", "b", CancellationToken.None));
    }

    [Fact]
    public async Task DownloadAsync_AsksForTheSize_AndKnowsWhenThereIsNone()
    {
        var cover = new FoundCover(new Guid("e75c0549-ad55-39e3-8025-c72c5d4a3c5d"), "", "", "");
        _web.Answer(HttpStatusCode.OK, "picture");
        _web.Answer(HttpStatusCode.NotFound, "");

        Assert.NotNull(await _archive.DownloadAsync(cover, CoverSize.Preview, CancellationToken.None));
        Assert.Null(await _archive.DownloadAsync(cover, CoverSize.Full, CancellationToken.None));

        Assert.EndsWith("/release-group/e75c0549-ad55-39e3-8025-c72c5d4a3c5d/front-250", _web.Requests[0], StringComparison.Ordinal);
        Assert.EndsWith("/front-1200", _web.Requests[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task MeasureAsync_AsksOnlyForTheStart()
    {
        _web.Answer(HttpStatusCode.PartialContent, "no picture");

        Assert.Null(await _archive.MeasureAsync(new FoundCover(Guid.NewGuid(), "", "", ""), CancellationToken.None));

        Assert.EndsWith("/front-1200", Assert.Single(_web.Requests), StringComparison.Ordinal);
        Assert.Equal("bytes=0-65535", _web.LastRange);
    }

    // Answers in the order given, then "busy" for ever.
    private sealed class ScriptedHandler : HttpMessageHandler
    {
        private readonly Queue<(HttpStatusCode Status, string Body)> _answers = new();

        public List<string> Requests { get; } = [];

        public string? LastRange { get; private set; }

        public string? LastUserAgent { get; private set; }

        public void Answer(HttpStatusCode status, string body) => _answers.Enqueue((status, body));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRange = request.Headers.Range?.ToString();
            LastUserAgent = request.Headers.UserAgent.ToString();
            Requests.Add(Uri.UnescapeDataString(request.RequestUri!.AbsoluteUri));
            var (status, body) = _answers.TryDequeue(out var answer) ? answer : (HttpStatusCode.ServiceUnavailable, "");
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
