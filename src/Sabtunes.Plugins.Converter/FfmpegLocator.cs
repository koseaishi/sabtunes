namespace Sabtunes.Plugins.Converter;

/// <summary>
/// Looks for FFmpeg in the folders of the PATH variable.
/// </summary>
internal sealed class FfmpegLocator : IFfmpegLocator
{
    public const string ConverterFile = "ffmpeg.exe";
    public const string ReaderFile = "ffprobe.exe";

    // Sabtunes keeps the PATH it was started with; the other two know what was installed since.
    private static readonly EnvironmentVariableTarget[] PathSources =
        [EnvironmentVariableTarget.Process, EnvironmentVariableTarget.User, EnvironmentVariableTarget.Machine];

    public IFfmpeg? Find(string? chosenPath) => FindIn([Path.GetDirectoryName(chosenPath) ?? "", .. GetProgramFolders()]);

    /// <summary>Takes the first folder that has both programs.</summary>
    /// <param name="folders">Where to look. Folders that are not full paths are passed over: they would depend on where
    /// Sabtunes was started.</param>
    /// <returns>FFmpeg, or <see langword="null"/>.</returns>
    public static IFfmpeg? FindIn(IEnumerable<string> folders) => folders
        .Where(folder => Path.IsPathFullyQualified(folder)
            && File.Exists(Path.Join(folder, ConverterFile)) && File.Exists(Path.Join(folder, ReaderFile)))
        .Select(folder => new Ffmpeg(Path.Join(folder, ConverterFile), Path.Join(folder, ReaderFile)))
        .FirstOrDefault();

    private static IEnumerable<string> GetProgramFolders() => PathSources
        .SelectMany(source => (Environment.GetEnvironmentVariable("PATH", source) ?? "").Split(Path.PathSeparator))
        .Select(folder => folder.Trim().Trim('"'));
}
