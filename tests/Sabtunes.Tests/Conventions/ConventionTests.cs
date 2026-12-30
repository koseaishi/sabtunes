using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Sabtunes.App.Views;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Infrastructure;
using Sabtunes.Plugins;
using Sabtunes.Plugins.Converter;
using Sabtunes.Plugins.CoverSearch;
using Sabtunes.Plugins.NowPlaying;

namespace Sabtunes.Tests.Conventions;

/// <summary>
/// The rules in AGENTS.md that no analyzer checks.
/// </summary>
public sealed partial class ConventionTests
{
    private const int LongestFile = 500;

    // Older than the limit. They may only get shorter: lower the number when one does, and never add one.
    private static readonly Dictionary<string, int> LongFiles = new()
    {
        ["src/Sabtunes.Core/Application/Playback/PlaybackService.cs"] = 779,
        ["tests/Sabtunes.Tests/App/MainWindowTests.cs"] = 586,
        ["tests/Sabtunes.Tests/App/SoundPictureWindowTests.cs"] = 583,
        ["tests/Sabtunes.Tests/Core/PlaybackServiceTests.cs"] = 636,
    };

    private static readonly Assembly[] Assemblies =
    [
        typeof(PlaybackService).Assembly, typeof(InfrastructureServiceCollectionExtensions).Assembly,
        typeof(MainWindow).Assembly, typeof(IPlugin).Assembly, typeof(CoverSearchViewModel).Assembly,
        typeof(ConverterViewModel).Assembly, typeof(NowPlayingPlugin).Assembly,
    ];

    private static readonly string Root = FindRoot();

    [Fact]
    public void Files_AreNotTooLong()
    {
        var tooLong = SourceFiles("src", "tests")
            .Select(path => (Path: path, Lines: File.ReadAllLines(Path.Join(Root, path)).Length))
            .Where(file => file.Lines > LongFiles.GetValueOrDefault(file.Path, LongestFile))
            .Select(file => $"{file.Path}: {file.Lines}");

        Assert.Empty(tooLong);
    }

    [Fact]
    public void Types_HaveNamesThatSayWhatTheyDo() => AssertNone(OwnTypes().Select(type => type.Name).Where(name => VagueName().IsMatch(name)));

    [Fact]
    public void Methods_ReturningATask_EndInAsync()
    {
        var misnamed = OwnTypes()
            .SelectMany(type => type.GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(method => !method.IsSpecialName && !method.Name.Contains('<', StringComparison.Ordinal)
                && IsAwaited(method.ReturnType) && !method.Name.EndsWith("Async", StringComparison.Ordinal))
            .Select(method => $"{method.DeclaringType}.{method.Name}");

        AssertNone(misnamed);
    }

    // One that throws takes the app down: nobody awaits it.
    [Fact]
    public void AsyncVoidMethods_CatchWhatGoesWrong() =>
        AssertNone(FilesWhere(text => AsyncVoid().Matches(text).Any(method => !TryBlock().IsMatch(method.Value)), "src"));

    [Fact]
    public void Core_KnowsNothingOfTheOuterLayers()
    {
        string[] allowed = ["System", "Microsoft.Extensions", "Sabtunes.Plugins"];

        var references = typeof(PlaybackService).Assembly.GetReferencedAssemblies().Select(assembly => assembly.Name!);

        AssertNone(references.Where(name => !allowed.Any(start => name.StartsWith(start, StringComparison.Ordinal))));
    }

    [Fact]
    public void Infrastructure_DoesNotKnowTheApp() => Assert.DoesNotContain(
        typeof(InfrastructureServiceCollectionExtensions).Assembly.GetReferencedAssemblies(), assembly => assembly.Name == "Sabtunes");

    // ICommand is in System.Windows.Input but not part of WPF. The font page lists the fonts Windows has installed.
    [Fact]
    public void ViewModels_UseNothingOfWpf() => AssertNone(
        FilesWhere(text => WpfNamespace().IsMatch(text), "src/Sabtunes.App/ViewModels")
            .Where(path => !path.EndsWith("/FontParameterViewModel.cs", StringComparison.Ordinal)));

    [Fact]
    public void Database_IsOnlyUsedByTheRepositories() => AssertNone(
        FilesWhere(text => text.Contains("Microsoft.Data.Sqlite", StringComparison.Ordinal), "src")
            .Where(path => !path.StartsWith("src/Sabtunes.Infrastructure/Data/", StringComparison.Ordinal)));

    // XAML hands an IServiceProvider to every markup extension, whether it wants one or not.
    [Fact]
    public void Services_AreInjectedAndNotLookedUp() => AssertNone(
        FilesWhere(text => ServiceLookup().IsMatch(text), "src")
            .Where(path => !CompositionRoot().IsMatch(path) && !path.EndsWith("/PhraseExtension.cs", StringComparison.Ordinal)));

    [Fact]
    public void Regions_AreNotUsed() => AssertNone(FilesWhere(text => Region().IsMatch(text), "src", "tests"));

    [Fact]
    public void Warnings_AreSuppressedWithAReason() =>
        AssertNone(FilesWhere(text => UnexplainedSuppression().IsMatch(text), "src", "tests"));

    private static void AssertNone(IEnumerable<string> offenders) => Assert.Empty(offenders.ToList());

    private static IEnumerable<Type> OwnTypes() => Assemblies
        .SelectMany(assembly => assembly.GetTypes())
        .Where(type => type.Namespace?.StartsWith("Sabtunes", StringComparison.Ordinal) == true
            && !type.IsDefined(typeof(CompilerGeneratedAttribute)));

    private static bool IsAwaited(Type type) => typeof(Task).IsAssignableFrom(type)
        || type == typeof(ValueTask)
        || (type.IsGenericType && type.GetGenericTypeDefinition() is var generic
            && (generic == typeof(ValueTask<>) || generic == typeof(IAsyncEnumerable<>)));

    private static IEnumerable<string> FilesWhere(Func<string, bool> condition, params string[] folders) =>
        SourceFiles(folders).Where(path => condition(File.ReadAllText(Path.Join(Root, path))));

    private static IEnumerable<string> SourceFiles(params string[] folders) => folders
        .SelectMany(folder => Directory.EnumerateFiles(Path.Join(Root, folder), "*.cs", SearchOption.AllDirectories))
        .Select(path => Path.GetRelativePath(Root, path).Replace('\\', '/'))
        .Where(path => !BuildOutput().IsMatch(path));

    private static string FindRoot([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Join(Path.GetDirectoryName(thisFile), "..", "..", ".."));

    [GeneratedRegex("(Managers?|Helpers?|Utils?|Utility|Utilities|Common|Misc|Base)(`\\d+)?$|^(Base|Common)[A-Z]")]
    private static partial Regex VagueName();

    [GeneratedRegex(@"^( *)[\w ]*async void .*?^\1\}", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex AsyncVoid();

    [GeneratedRegex(@"\btry\s*\{")]
    private static partial Regex TryBlock();

    [GeneratedRegex(@"System\.Windows(?!\.Input;)")]
    private static partial Regex WpfNamespace();

    [GeneratedRegex(@"\bIServiceProvider\b|\.Get(Required)?Service\b")]
    private static partial Regex ServiceLookup();

    [GeneratedRegex(@"ServiceCollectionExtensions\.cs$|/App\.xaml\.cs$|/ThemeStudioLauncher\.cs$")]
    private static partial Regex CompositionRoot();

    [GeneratedRegex(@"^\s*#region", RegexOptions.Multiline)]
    private static partial Regex Region();

    [GeneratedRegex(@"^\s*#pragma warning disable [\w, ]*\r?$|\[(assembly: )?SuppressMessage\((?![^\]]*Justification = ""[^""])", RegexOptions.Multiline)]
    private static partial Regex UnexplainedSuppression();

    [GeneratedRegex("/(bin|obj)/")]
    private static partial Regex BuildOutput();
}
