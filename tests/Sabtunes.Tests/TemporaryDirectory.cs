using Microsoft.Data.Sqlite;

namespace Sabtunes.Tests;

/// <summary>
/// A unique temp folder deleted after the test.
/// </summary>
internal sealed class TemporaryDirectory : IDisposable
{
    public TemporaryDirectory()
    {
        Path = System.IO.Path.Join(System.IO.Path.GetTempPath(), "sabtunes-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose()
    {
        // Pooled connections keep the database file open; release them so the folder can be deleted.
        SqliteConnection.ClearAllPools();
        Directory.Delete(Path, recursive: true);
    }
}
