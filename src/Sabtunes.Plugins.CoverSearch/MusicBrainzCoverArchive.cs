using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sabtunes.Plugins.CoverSearch;

/// <summary>
/// The Cover Art Archive, searched through MusicBrainz. Both are free and open, and need no key.
/// </summary>
public sealed partial class MusicBrainzCoverArchive : ICoverArchive, IDisposable
{
    // MusicBrainz asks every app to say where its makers can be reached.
    private const string UserAgent = "Sabtunes/1.0 ( https://github.com/koseaishi/sabtunes )";
    private const int MaximumResults = 24;
    private const int YearLength = 4;
    private const int Attempts = 4;

    // Far more than any cover of 1200 pixels; stops a wrong answer from filling the memory.
    private const int MaximumPictureBytes = 30 * 1024 * 1024;

    // The size stands near the start of the file, after any color profile.
    private const int MeasuredBytes = 64 * 1024;

    private static readonly Uri SearchEndpoint = new("https://musicbrainz.org/ws/2/release-group/");
    private static readonly Uri PictureEndpoint = new("https://coverartarchive.org/release-group/");

    // The archive often takes over ten seconds for a picture nobody asked for lately.
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(40);

    // MusicBrainz allows one search a second, and answers "busy" beyond that or when it is under load.
    private static readonly TimeSpan DefaultPause = TimeSpan.FromSeconds(1.5);

    private readonly HttpClient _http;
    private readonly TimeSpan _pause;

    public MusicBrainzCoverArchive()
        : this(new SocketsHttpHandler(), DefaultPause)
    {
    }

    internal MusicBrainzCoverArchive(HttpMessageHandler handler, TimeSpan pause)
    {
        _pause = pause;
        _http = new HttpClient(handler) { Timeout = RequestTimeout, MaxResponseContentBufferSize = MaximumPictureBytes };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    public void Dispose() => _http.Dispose();

    public async Task<IReadOnlyList<FoundCover>> SearchAsync(string artist, string album, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(artist);
        ArgumentNullException.ThrowIfNull(album);

        var exact = new[] { Phrase("releasegroup", album), Phrase("artist", artist) }.Where(part => part.Length > 0).ToList();
        if (exact.Count == 0)
        {
            return [];
        }

        var found = await SearchAsync(string.Join(" AND ", exact), cancellationToken).ConfigureAwait(false);
        if (found.Count > 0)
        {
            return found;
        }

        // Tags often say more than the title, such as "(Remastered)" or "[Disc 1]": then any of the words may match.
        await Task.Delay(_pause, cancellationToken).ConfigureAwait(false);
        var words = WordPattern().Matches($"{album} {artist}").Select(match => match.Value.ToLowerInvariant());
        return await SearchAsync(string.Join(' ', words), cancellationToken).ConfigureAwait(false);
    }

    public async Task<byte[]?> DownloadAsync(FoundCover cover, CoverSize size, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cover);

        return await GetAsync(PictureAddress(cover, size), part: null, cancellationToken).ConfigureAwait(false);
    }

    public async Task<PictureSize?> MeasureAsync(FoundCover cover, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cover);

        var part = new RangeHeaderValue(0, MeasuredBytes - 1);
        var start = await GetAsync(PictureAddress(cover, CoverSize.Full), part, cancellationToken).ConfigureAwait(false);

        // The archive makes its smaller sizes as JPEG, whatever the original was.
        return start is null ? null : PictureSize.ReadJpeg(start);
    }

    private static Uri PictureAddress(FoundCover cover, CoverSize size) =>
        new(PictureEndpoint, $"{cover.Id:D}/{(size == CoverSize.Preview ? "front-250" : "front-1200")}");

    // In quotes only these two characters mean anything.
    private static string Phrase(string field, string text) => string.IsNullOrWhiteSpace(text)
        ? ""
        : $"{field}:\"{text.Trim().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"";

    private async Task<IReadOnlyList<FoundCover>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        if (query.Length == 0)
        {
            return [];
        }

        var address = new Uri(SearchEndpoint, $"?fmt=json&limit={MaximumResults}&query={Uri.EscapeDataString(query)}");
        var answer = await GetAsync(address, part: null, cancellationToken).ConfigureAwait(false) ?? throw new CoverArchiveException(CoverPhrase.Of("The cover archive is busy or cannot be reached."));
        try
        {
            using var json = JsonDocument.Parse(answer);
            return json.RootElement.GetProperty("release-groups").EnumerateArray().Select(ReadRelease).ToList();
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new CoverArchiveException(CoverPhrase.Of("The cover archive gave an answer that makes no sense."), ex);
        }
    }

    private static FoundCover ReadRelease(JsonElement release)
    {
        // "A feat. B" comes as two credits, the first with " feat. " as what joins it to the next.
        var artist = string.Concat(release.GetProperty("artist-credit").EnumerateArray()
            .Select(credit => ReadText(credit, "name") + ReadText(credit, "joinphrase")));
        var date = ReadText(release, "first-release-date");
        return new FoundCover(
            release.GetProperty("id").GetGuid(),
            ReadText(release, "title"),
            artist,
            date.Length >= YearLength ? date[..YearLength] : "");
    }

    private static string ReadText(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.GetString() ?? "" : "";

    // Returns null when there is nothing at the address.
    private async Task<byte[]?> GetAsync(Uri address, RangeHeaderValue? part, CancellationToken cancellationToken)
    {
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, address);
                request.Headers.Range = part;
                using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return null;
                }

                if (response.StatusCode == HttpStatusCode.ServiceUnavailable && attempt < Attempts)
                {
                    await Task.Delay(_pause, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException
            || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            // The last one is the time limit running out, not the user stopping it.
            throw new CoverArchiveException(CoverPhrase.Of("The cover archive is busy or cannot be reached."), ex);
        }
    }

    [GeneratedRegex(@"[\p{L}\p{M}\p{N}]+")]
    private static partial Regex WordPattern();
}
