namespace Sabtunes.Core.Application.Scrobbling;

/// <summary>
/// The Last.fm API account that requests are made with: the one built in, or one the user created on their own profile.
/// </summary>
/// <param name="ApiKey">The API key.</param>
/// <param name="Secret">The shared secret that signs requests.</param>
public sealed record LastFmApp(string ApiKey, string Secret)
{
    /// <summary>Leaves the key and the secret out, so they never reach a log.</summary>
    /// <returns>A text without them.</returns>
    public override string ToString() => nameof(LastFmApp);
}
