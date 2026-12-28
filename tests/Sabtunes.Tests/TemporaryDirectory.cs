using System.Diagnostics.CodeAnalysis;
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

    [SuppressMessage("Usage", "RS0030", Justification = "Dispose cannot wait asynchronously.")]
    public void Dispose()
    {
        // Pooled connections keep the database file open; release them so the folder can be deleted. A load still
        // running in the background (view models load on the thread pool) holds its connection a moment longer.
        for (var attempt = 1; ; attempt++)
        {
            SqliteConnection.ClearAllPools();
            try
            {
                Directory.Delete(Path, recursive: true);
                return;
            }
            catch (IOException) when (attempt < 20)
            {
                Thread.Sleep(25);
            }
        }
    }
}
