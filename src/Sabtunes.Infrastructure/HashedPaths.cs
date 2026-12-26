using System.Security.Cryptography;
using System.Text;

namespace Sabtunes.Infrastructure;

/// <summary>
/// Names files after the hash of what they belong to, as <c>&lt;xx&gt;\&lt;hash&gt;</c>. The folders of the first two
/// characters keep any one of them from holding more than a few hundred files.
/// </summary>
internal static class HashedPaths
{
    private const int ShardLength = 2;

    // 160 bits of SHA-256 is far beyond collision range for a music library and keeps names short.
    private const int HashHexLength = 40;

    /// <summary>Gets the path of a file.</summary>
    /// <param name="root">The folder of all such files.</param>
    /// <param name="key">What the file belongs to.</param>
    /// <param name="extension">The file's extension, with its dot.</param>
    /// <returns>The path.</returns>
    public static string Find(string root, string key, string extension)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))).ToLowerInvariant()[..HashHexLength];
        return Path.Join(root, hash[..ShardLength], hash + extension);
    }
}
