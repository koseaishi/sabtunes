using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Scrobbling;

namespace Sabtunes.Infrastructure.Scrobbling;

/// <summary>
/// <see cref="ILastFmClient"/> over the Last.fm web API 2.0.
/// </summary>
internal sealed partial class LastFmClient : ILastFmClient, IDisposable
{
    private const string BuiltInAppName = "lastfm-app.json";
    private const string UserAgent = "Sabtunes/1.0";
    private const string ErrorProperty = "error";
    private const string UnreachableMessage = "Last.fm cannot be reached right now.";

    private static readonly JsonSerializerOptions AppFileOptions = new(JsonSerializerDefaults.Web);
    private static readonly Uri Endpoint = new("https://ws.audioscrobbler.com/2.0/");
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ConnectionLifetime = TimeSpan.FromMinutes(10);

    private readonly HttpClient _http;

    public LastFmClient(ILogger<LastFmClient> logger)
        : this(new SocketsHttpHandler { PooledConnectionLifetime = ConnectionLifetime }, logger)
    {
    }

    internal LastFmClient(HttpMessageHandler handler, ILogger<LastFmClient> logger)
    {
        BuiltInApp = ReadBuiltInApp(logger);
        _http = new HttpClient(handler) { Timeout = RequestTimeout };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    public LastFmApp? BuiltInApp { get; }

    public void Dispose() => _http.Dispose();

    public async Task<string> GetTokenAsync(LastFmApp app, CancellationToken cancellationToken)
    {
        using var answer = await SendAsync(app, "auth.getToken", [], cancellationToken).ConfigureAwait(false);
        return ReadText(answer.RootElement, "token");
    }

    public Uri GetApprovalPage(LastFmApp app, string token) =>
        new($"https://www.last.fm/api/auth/?api_key={Uri.EscapeDataString(app.ApiKey)}&token={Uri.EscapeDataString(token)}");

    public async Task<LastFmAccount> GetAccountAsync(LastFmApp app, string token, CancellationToken cancellationToken)
    {
        using var answer = await SendAsync(app, "auth.getSession", new() { ["token"] = token }, cancellationToken).ConfigureAwait(false);
        return answer.RootElement.TryGetProperty("session", out var session)
            ? new LastFmAccount(app, ReadText(session, "name"), ReadText(session, "key"), IsEnabled: true)
            : throw NotUnderstood();
    }

    public async Task SetNowPlayingAsync(LastFmAccount account, Scrobble playing, CancellationToken cancellationToken)
    {
        var parameters = Describe(playing, suffix: "");
        parameters["sk"] = account.SessionKey;
        using var answer = await SendAsync(account.App, "track.updateNowPlaying", parameters, cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> ScrobbleAsync(LastFmAccount account, IReadOnlyList<Scrobble> scrobbles, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(scrobbles.Count, ILastFmClient.BatchSize);

        var parameters = new Dictionary<string, string> { ["sk"] = account.SessionKey };
        for (var i = 0; i < scrobbles.Count; i++)
        {
            var suffix = string.Create(CultureInfo.InvariantCulture, $"[{i}]");
            foreach (var (name, value) in Describe(scrobbles[i], suffix))
            {
                parameters[name] = value;
            }

            var started = new DateTimeOffset(scrobbles[i].StartedUtc, TimeSpan.Zero).ToUnixTimeSeconds();
            parameters["timestamp" + suffix] = started.ToString(CultureInfo.InvariantCulture);
        }

        using var answer = await SendAsync(account.App, "track.scrobble", parameters, cancellationToken).ConfigureAwait(false);
        return ReadIgnoredCount(answer.RootElement);
    }

    /// <summary>Reads an API account from its file.</summary>
    /// <param name="file">JSON with "apiKey" and "secret".</param>
    /// <param name="logger">Told when the file is damaged.</param>
    /// <returns>The account, or <see langword="null"/> when the file is damaged or one of the two is empty.</returns>
    internal static LastFmApp? ReadApp(Stream file, ILogger<LastFmClient> logger)
    {
        try
        {
            var app = JsonSerializer.Deserialize<LastFmApp>(file, AppFileOptions);
            return string.IsNullOrWhiteSpace(app?.ApiKey) || string.IsNullOrWhiteSpace(app.Secret)
                ? null
                : new LastFmApp(app.ApiKey.Trim(), app.Secret.Trim());
        }
        catch (JsonException)
        {
            // Without details, which could quote the secret.
            LogBuiltInAppDamaged(logger);
            return null;
        }
    }

    /// <summary>Signs a request: every parameter in byte order of its name, then the secret, hashed.</summary>
    /// <param name="parameters">The parameters, without "format".</param>
    /// <param name="secret">The shared secret.</param>
    /// <returns>The signature.</returns>
    [SuppressMessage("Security", "CA5351:Do Not Use Broken Cryptographic Algorithms", Justification = "Last.fm requires MD5 signatures.")]
    internal static string Sign(IReadOnlyDictionary<string, string> parameters, string secret)
    {
        var text = new StringBuilder();
        foreach (var (name, value) in parameters.OrderBy(parameter => parameter.Key, StringComparer.Ordinal))
        {
            text.Append(name).Append(value);
        }

        return Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(text.Append(secret).ToString()))).ToLowerInvariant();
    }

    private static LastFmApp? ReadBuiltInApp(ILogger<LastFmClient> logger)
    {
        using var file = typeof(LastFmClient).Assembly.GetManifestResourceStream(BuiltInAppName);
        return file is null ? null : ReadApp(file, logger);
    }

    private static Dictionary<string, string> Describe(Scrobble scrobble, string suffix)
    {
        var parameters = new Dictionary<string, string>
        {
            ["artist" + suffix] = scrobble.Artist,
            ["track" + suffix] = scrobble.Title,
            ["duration" + suffix] = ((int)scrobble.Duration.TotalSeconds).ToString(CultureInfo.InvariantCulture),
        };
        if (scrobble.Album.Length > 0)
        {
            parameters["album" + suffix] = scrobble.Album;
        }

        if (scrobble.AlbumArtist.Length > 0)
        {
            parameters["albumArtist" + suffix] = scrobble.AlbumArtist;
        }

        if (scrobble.TrackNumber > 0)
        {
            parameters["trackNumber" + suffix] = scrobble.TrackNumber.ToString(CultureInfo.InvariantCulture);
        }

        return parameters;
    }

    // Always POST: Last.fm requires it for everything that writes and accepts it for the rest.
    private async Task<JsonDocument> SendAsync(
        LastFmApp app,
        string method,
        Dictionary<string, string> parameters,
        CancellationToken cancellationToken)
    {
        parameters["method"] = method;
        parameters["api_key"] = app.ApiKey;
        parameters["api_sig"] = Sign(parameters, app.Secret);
        parameters["format"] = "json";
        try
        {
            using var content = new FormUrlEncodedContent(parameters);
            using var response = await _http.PostAsync(Endpoint, content, cancellationToken).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return ReadAnswer(response.StatusCode, body);
        }
        catch (HttpRequestException ex)
        {
            throw new LastFmException(LastFmProblem.Temporary, UnreachableMessage, ex);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new LastFmException(LastFmProblem.Temporary, UnreachableMessage, ex);
        }
    }

    // The body decides, not the HTTP status: errors can come with status 200.
    private static JsonDocument ReadAnswer(HttpStatusCode status, string body)
    {
        JsonDocument answer;
        try
        {
            answer = JsonDocument.Parse(body);
        }
        catch (JsonException ex)
        {
            // Not from the API itself, such as an error page or a hotel's login page.
            throw new LastFmException(LastFmProblem.Temporary, UnreachableMessage, ex);
        }

        var root = answer.RootElement;
        if (root.ValueKind == JsonValueKind.Object && !root.TryGetProperty(ErrorProperty, out _) && (int)status < 400)
        {
            return answer;
        }

        using (answer)
        {
            throw CreateError(root);
        }
    }

    // The codes are listed at https://www.last.fm/api/errorcodes.
    private static LastFmException CreateError(JsonElement answer)
    {
        var code = answer.ValueKind == JsonValueKind.Object && answer.TryGetProperty(ErrorProperty, out var error) && error.TryGetInt32(out var number)
            ? number
            : 0;
        return code switch
        {
            6 => new LastFmException(LastFmProblem.InvalidPlay, Phrase.Of("Last.fm does not accept what was sent.")),
            4 or 9 => new LastFmException(LastFmProblem.Disconnected, Phrase.Of("Last.fm no longer accepts this connection. Connect again.")),
            10 => new LastFmException(LastFmProblem.Refused, Phrase.Of("Last.fm does not know this API key.")),
            13 => new LastFmException(LastFmProblem.Refused, Phrase.Of("The shared secret does not belong to this API key.")),
            14 => new LastFmException(LastFmProblem.NotApproved, Phrase.Of("Not approved yet. Allow Sabtunes in the browser first.")),
            15 => new LastFmException(LastFmProblem.Refused, Phrase.Of("That took too long. Connect again.")),
            26 => new LastFmException(LastFmProblem.Refused, Phrase.Of("Last.fm has suspended this API key.")),
            0 or 2 or 8 or 11 or 16 or 29 => new LastFmException(LastFmProblem.Temporary, Phrase.Of("Last.fm is busy right now.")),
            _ => new LastFmException(LastFmProblem.Refused, Phrase.With("Last.fm refused the request (error {0}).", code)),
        };
    }

    // Only informative, so an answer without it is fine.
    private static int ReadIgnoredCount(JsonElement answer) =>
        answer.TryGetProperty("scrobbles", out var scrobbles) && scrobbles.ValueKind == JsonValueKind.Object
        && scrobbles.TryGetProperty("@attr", out var counts) && counts.ValueKind == JsonValueKind.Object
        && counts.TryGetProperty("ignored", out var ignored) && ignored.ValueKind == JsonValueKind.Number
        && ignored.TryGetInt32(out var count)
            ? count
            : 0;

    private static string ReadText(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.GetString() is { Length: > 0 } text ? text : throw NotUnderstood();

    [LoggerMessage(Level = LogLevel.Warning, Message = "The built-in Last.fm account is damaged; users need an API key of their own")]
    private static partial void LogBuiltInAppDamaged(ILogger logger);

    private static LastFmException NotUnderstood() => new(LastFmProblem.Temporary, Phrase.Of("Last.fm gave an answer Sabtunes does not understand."));
}
