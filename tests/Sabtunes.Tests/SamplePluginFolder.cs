namespace Sabtunes.Tests;

/// <summary>
/// The sample plugin, copied beside the tests when they are built.
/// </summary>
internal static class SamplePluginFolder
{
    public const string Id = "sample";

    public const string CountFile = "count.txt";

    /// <summary>Gets the folder that holds the plugin's folder.</summary>
    public static string Root { get; } = Path.Join(AppContext.BaseDirectory, "sample-plugins");
}
