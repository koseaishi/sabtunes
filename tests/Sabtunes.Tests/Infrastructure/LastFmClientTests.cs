using System.Net;
using System.Net.Http;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Scrobbling;
using Sabtunes.Infrastructure.Scrobbling;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Infrastructure;

public sealed class LastFmClientTests : IDisposable
{
    private readonly ScriptedHandler _handler = new();
    private readonly LastFmClient _client;

    public LastFmClientTests()
    {
        _client = new LastFmClient(_handler, NullLogger<LastFmClient>.Instance);
    }

    public void Dispose()
    {
        _client.Dispose();
        _handler.Dispose();
    }

    [Fact]
    public void Sign_JoinsParametersByNameAndAddsTheSecret()
    {
        var signature = LastFmClient.Sign(new Dictionary<string, string> { ["track"] = "é", ["api_key"] = "k", ["method"] = "m" }, "secret");

        // MD5 of "api_keykmethodmtrackésecret".
        Assert.Equal("50bb5cb9a762682cfafc73a912038401", signature);
    }

    [Theory]
    [InlineData("""{ "apiKey": "key", "secret": "secret" }""", true)]
    [InlineData("""{ "apiKey": " key ", "secret": "secret\n" }""", true)]
    [InlineData("""{ "apiKey": "", "secret": "secret" }""", false)]
    [InlineData("""{ "apiKey": "key", "secret": "secret", }""", false)]
    [InlineData("", false)]
    public void ReadApp_File_CountsOnlyWhenComplete(string json, bool isComplete)
    {
        using var file = new MemoryStream(Encoding.UTF8.GetBytes(json));

        Assert.Equal(isComplete ? FakeLastFm.App : null, LastFmClient.ReadApp(file, NullLogger<LastFmClient>.Instance));
    }

    [Fact]
    public async Task GetAccountAsync_Approved_ReturnsTheProfile()
    {
        _handler.Body = """{"session":{"subscriber":0,"name":"listener","key":"session"}}""";

        Assert.Equal(FakeLastFm.Account, await _client.GetAccountAsync(FakeLastFm.App, "token", CancellationToken.None));

        Assert.Equal("auth.getSession", _handler.Sent["method"]);
        Assert.Equal("json", _handler.Sent["format"]);
        Assert.Equal("9ac306496295a8866c4a8673395540eb", _handler.Sent["api_sig"]);
    }

    [Fact]
    public async Task ScrobbleAsync_SeveralPlays_NumbersThemAndLeavesOutWhatIsUnknown()
    {
        var started = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Scrobble[] plays =
        [
            new("A", "One & two", "Album", "AA", 3, TimeSpan.FromSeconds(200), started),
            new("B", "Two", "", "", 0, TimeSpan.FromSeconds(100), started.AddMinutes(5)),
        ];

        _handler.Body = """{"scrobbles":{"@attr":{"accepted":1,"ignored":1}}}""";

        Assert.Equal(1, await _client.ScrobbleAsync(FakeLastFm.Account, plays, CancellationToken.None));

        Assert.Equal("One & two", _handler.Sent["track[0]"]);
        Assert.Equal("Album", _handler.Sent["album[0]"]);
        Assert.Equal("3", _handler.Sent["trackNumber[0]"]);
        Assert.Equal("1767225600", _handler.Sent["timestamp[0]"]);
        Assert.Equal("B", _handler.Sent["artist[1]"]);
        Assert.Equal("session", _handler.Sent["sk"]);
        Assert.DoesNotContain("album[1]", _handler.Sent.Keys);
        Assert.DoesNotContain("trackNumber[1]", _handler.Sent.Keys);
    }

    [Theory]
    [InlineData("""{"error":9,"message":"x"}""", HttpStatusCode.Forbidden, LastFmProblem.Disconnected)]
    [InlineData("""{"error":14,"message":"x"}""", HttpStatusCode.OK, LastFmProblem.NotApproved)]
    [InlineData("""{"error":6,"message":"x"}""", HttpStatusCode.BadRequest, LastFmProblem.InvalidPlay)]
    [InlineData("""{"error":10,"message":"x"}""", HttpStatusCode.Forbidden, LastFmProblem.Refused)]
    [InlineData("""{"error":29,"message":"x"}""", HttpStatusCode.TooManyRequests, LastFmProblem.Temporary)]
    [InlineData("<html>login</html>", HttpStatusCode.OK, LastFmProblem.Temporary)]
    [InlineData("[]", HttpStatusCode.OK, LastFmProblem.Temporary)]
    [InlineData("{}", HttpStatusCode.OK, LastFmProblem.Temporary)]
    public async Task GetTokenAsync_BadAnswer_TellsWhatToDo(string body, HttpStatusCode status, LastFmProblem expected)
    {
        _handler.Body = body;
        _handler.Status = status;

        var error = await Assert.ThrowsAsync<LastFmException>(() => _client.GetTokenAsync(FakeLastFm.App, CancellationToken.None));

        Assert.Equal(expected, error.Problem);
    }

    [Fact]
    public async Task GetTokenAsync_Offline_IsTemporary()
    {
        _handler.Failure = new HttpRequestException("no network");

        var error = await Assert.ThrowsAsync<LastFmException>(() => _client.GetTokenAsync(FakeLastFm.App, CancellationToken.None));

        Assert.Equal(LastFmProblem.Temporary, error.Problem);
    }

    /// <summary>Answers every request the same way, without a network.</summary>
    private sealed class ScriptedHandler : HttpMessageHandler
    {
        public string Body { get; set; } = "{}";

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public HttpRequestException? Failure { get; set; }

        public Dictionary<string, string> Sent { get; private set; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Failure is not null)
            {
                throw Failure;
            }

            var form = await request.Content!.ReadAsStringAsync(cancellationToken);
            Sent = form.Split('&').Select(pair => pair.Split('=')).ToDictionary(pair => WebUtility.UrlDecode(pair[0]), pair => WebUtility.UrlDecode(pair[1]));
            return new HttpResponseMessage(Status) { Content = new StringContent(Body) };
        }
    }
}
