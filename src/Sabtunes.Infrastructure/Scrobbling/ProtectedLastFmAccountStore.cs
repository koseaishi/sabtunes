using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Scrobbling;

namespace Sabtunes.Infrastructure.Scrobbling;

/// <summary>
/// Keeps the Last.fm profile in a file encrypted for this Windows user, apart from the readable settings file.
/// </summary>
internal sealed partial class ProtectedLastFmAccountStore : ILastFmAccountStore
{
    private readonly string _path;
    private readonly ILogger<ProtectedLastFmAccountStore> _logger;

    public ProtectedLastFmAccountStore(StoragePaths paths, ILogger<ProtectedLastFmAccountStore> logger)
    {
        _path = paths.LastFmAccountPath;
        _logger = logger;
    }

    public LastFmAccount? Load()
    {
        if (!File.Exists(_path))
        {
            return null;
        }

        try
        {
            var json = ProtectedData.Unprotect(File.ReadAllBytes(_path), optionalEntropy: null, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<LastFmAccount>(json);
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException or UnauthorizedAccessException)
        {
            // Such as a file copied from another computer: the user connects again.
            LogUnreadable(ex.Message);
            return null;
        }
    }

    public void Save(LastFmAccount? account)
    {
        if (account is null)
        {
            File.Delete(_path);
            return;
        }

        var bytes = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(account), optionalEntropy: null, DataProtectionScope.CurrentUser);
        Directory.CreateDirectory(Path.GetDirectoryName(_path) ?? _path);
        var temporaryPath = _path + ".tmp";
        File.WriteAllBytes(temporaryPath, bytes);
        File.Move(temporaryPath, _path, overwrite: true);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The saved Last.fm profile cannot be read: {Reason}")]
    private partial void LogUnreadable(string reason);
}
