using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.Sqlite;
using Sabtunes.Core.Application.Artwork;

namespace Sabtunes.Infrastructure.Data;

/// <summary>
/// <see cref="ICoverOverrideStore"/> in the library database, held in memory once read: the artwork pass asks
/// for every album.
/// </summary>
internal sealed class CoverOverrideRepository : ICoverOverrideStore
{
    private const string SelectAllSql = "SELECT folder, image_path FROM cover_overrides;";

    private const string UpsertSql = """
        INSERT INTO cover_overrides (folder, image_path) VALUES ($folder, $image)
        ON CONFLICT (folder) DO UPDATE SET image_path = excluded.image_path;
        """;

    private const string DeleteSql = "DELETE FROM cover_overrides WHERE folder = $folder;";

    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly Lazy<ConcurrentDictionary<string, string>> _byFolder;

    public CoverOverrideRepository(SqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
        _byFolder = new Lazy<ConcurrentDictionary<string, string>>(Load);
    }

    public string? Find(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return _byFolder.Value.TryGetValue(Normalize(folder), out var image) ? image : null;
    }

    public void Set(IReadOnlyCollection<string> folders, string imagePath)
    {
        ArgumentNullException.ThrowIfNull(folders);
        ArgumentException.ThrowIfNullOrEmpty(imagePath);
        Write(folders, UpsertSql, imagePath);
        foreach (var folder in folders)
        {
            _byFolder.Value[Normalize(folder)] = imagePath;
        }
    }

    public void Clear(IReadOnlyCollection<string> folders)
    {
        ArgumentNullException.ThrowIfNull(folders);
        Write(folders, DeleteSql, imagePath: null);
        foreach (var folder in folders)
        {
            _byFolder.Value.TryRemove(Normalize(folder), out _);
        }
    }

    // Paths are compared case-insensitively and without a trailing separator, as Windows does.
    private static string Normalize(string folder) => Path.TrimEndingDirectorySeparator(folder);

    private ConcurrentDictionary<string, string> Load()
    {
        var byFolder = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var connection = _connectionFactory.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectAllSql;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            byFolder[Normalize(reader.GetString(0))] = reader.GetString(1);
        }

        return byFolder;
    }

    [SuppressMessage("Security", "CA2100", Justification = "Every caller passes a constant; values are parameters.")]
    private void Write(IReadOnlyCollection<string> folders, string sql, string? imagePath)
    {
        using var connection = _connectionFactory.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        var folderParameter = command.Parameters.Add("$folder", SqliteType.Text);
        if (imagePath is not null)
        {
            command.Parameters.AddWithValue("$image", imagePath);
        }

        foreach (var folder in folders)
        {
            folderParameter.Value = Normalize(folder);
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }
}
