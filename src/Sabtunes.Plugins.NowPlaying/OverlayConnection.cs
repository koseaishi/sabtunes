using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text.Json;

namespace Sabtunes.Plugins.NowPlaying;

/// <summary>
/// Sends songs to whatever listens at Tuna's address on this computer.
/// </summary>
internal sealed class OverlayConnection : IDisposable
{
    // Where Tuna listens. The number rather than "localhost", which tries IPv6 first and is slow when nobody answers.
    private static readonly Uri Address = new("http://127.0.0.1:1608/");
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(2);

    private readonly HttpClient _client;

    public OverlayConnection(HttpMessageHandler handler)
    {
        _client = new HttpClient(handler) { Timeout = LongestWait };
    }

    /// <summary>Sends a song. That nobody listens is normal: the overlay is only open while streaming.</summary>
    /// <param name="track">The song.</param>
    /// <param name="cancellationToken">Stops sending.</param>
    /// <returns>Whether it was received.</returns>
    public async Task<bool> TrySendAsync(TunaTrack track, CancellationToken cancellationToken)
    {
        // Bytes rather than JsonContent, which leaves out the length that simple listeners need.
        using var content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(new TunaMessage(track)));
        content.Headers.ContentType = new MediaTypeHeaderValue(MediaTypeNames.Application.Json);
        try
        {
            using var response = await _client.PostAsync(Address, content, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException
            || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            // Nobody there, or no answer in time.
            return false;
        }
    }

    public void Dispose() => _client.Dispose();
}
