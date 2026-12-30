using System.Net;
using System.Net.Http;
using System.Threading.Channels;

namespace Sabtunes.Tests.Fakes;

/// <summary>Receives what is sent to a stream overlay.</summary>
internal sealed class FakeOverlay : HttpMessageHandler
{
    private readonly Channel<string> _received = Channel.CreateUnbounded<string>();

    /// <summary>Gets or sets a value indicating whether anybody listens.</summary>
    public bool IsOpen { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether messages are received but never answered.</summary>
    public bool IsSilent { get; set; }

    /// <summary>Gets the length the last message said it has.</summary>
    public long? ContentLength { get; private set; }

    /// <summary>Waits for the next message.</summary>
    /// <returns>Its JSON.</returns>
    public Task<string> ReceiveAsync() => _received.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!IsOpen)
        {
            throw new HttpRequestException("nobody listens");
        }

        ContentLength = request.Content!.Headers.ContentLength; // A message always has content.
        _received.Writer.TryWrite(await request.Content.ReadAsStringAsync(cancellationToken));
        if (IsSilent)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }

        return new HttpResponseMessage(HttpStatusCode.OK);
    }
}
