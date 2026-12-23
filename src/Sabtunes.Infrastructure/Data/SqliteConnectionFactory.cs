using Microsoft.Data.Sqlite;

namespace Sabtunes.Infrastructure.Data;

/// <summary>
/// Opens configured SQLite connections. Connections are pooled, so open one per unit of work.
/// </summary>
internal sealed class SqliteConnectionFactory
{
    // Applied per connection: these pragmas do not persist in the database file.
    private const string ConnectionPragmas =
        "PRAGMA foreign_keys = ON; PRAGMA synchronous = NORMAL; PRAGMA busy_timeout = 5000;";

    private readonly string _connectionString;

    public SqliteConnectionFactory(StoragePaths paths)
    {
        Directory.CreateDirectory(paths.DataRoot);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = paths.DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = true,
        }.ToString();
    }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = ConnectionPragmas;
            command.ExecuteNonQuery();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }
}
