using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Plugins;
using Sabtunes.Infrastructure;
using Sabtunes.Infrastructure.Plugins;
using Sabtunes.Plugins;

namespace Sabtunes.Tests.Infrastructure;

public sealed class FolderPluginSourceTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly StoragePaths _paths;
    private readonly FolderPluginSource _source;

    public FolderPluginSourceTests()
    {
        _paths = new StoragePaths(_directory.Path) { BuiltInPluginRoot = SamplePluginFolder.Root };
        _source = new FolderPluginSource(_paths, NullLogger<FolderPluginSource>.Instance);
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Find_NoFolders_FindsNothing()
    {
        var paths = new StoragePaths(_directory.Path) { BuiltInPluginRoot = Path.Join(_directory.Path, "none") };

        Assert.Empty(new FolderPluginSource(paths, NullLogger<FolderPluginSource>.Instance).Find());
    }

    [Fact]
    public void Find_ReadsTheManifest()
    {
        var plugin = Assert.Single(_source.Find());

        Assert.Equal(SamplePluginFolder.Id, plugin.Manifest.Id);
        Assert.Equal("1.2", plugin.Manifest.Version);
        Assert.Equal(PluginOrigin.BuiltIn, plugin.Origin);
    }

    [Fact]
    public void Find_UserPluginWithABuiltInId_KeepsTheBuiltInOne()
    {
        AddUserPlugin("copy", "id", SamplePluginFolder.Id);
        AddUserPlugin("other", "id", "other");

        var plugins = _source.Find();

        Assert.Equal(2, plugins.Count);
        Assert.Equal(PluginOrigin.BuiltIn, plugins.Single(plugin => plugin.Manifest.Id == SamplePluginFolder.Id).Origin);
        Assert.Equal(PluginOrigin.AddedByUser, plugins.Single(plugin => plugin.Manifest.Id == "other").Origin);
    }

    [Theory]
    [InlineData("id", @"..\..\outside")]
    [InlineData("id", "Upper")]
    [InlineData("id", null)]
    [InlineData("name", "")]
    [InlineData("assembly", @"..\other.dll")]
    [InlineData("assembly", @"C:\other.dll")]
    [InlineData("assembly", "other.exe")]
    public void Find_ManifestWithAValueNotAllowed_IsSkipped(string key, string? value)
    {
        AddUserPlugin("bad", key, value);

        Assert.DoesNotContain(_source.Find(), plugin => plugin.Origin == PluginOrigin.AddedByUser);
    }

    [Fact]
    public void Find_DamagedOrMissingManifest_IsSkipped()
    {
        Directory.CreateDirectory(Path.Join(_paths.PluginRoot, "empty"));
        var damaged = Directory.CreateDirectory(Path.Join(_paths.PluginRoot, "damaged")).FullName;
        File.WriteAllText(Path.Join(damaged, "plugin.json"), "{ not json");

        Assert.Single(_source.Find());
    }

    [Fact]
    public void Load_RealDll_CreatesANewPluginEachTime()
    {
        var plugin = Assert.Single(_source.Find());

        using var first = _source.Load(plugin)();
        using var second = _source.Load(plugin)();

        Assert.Equal("SamplePlugin", first.GetType().Name);
        Assert.NotSame(first, second);
        Assert.Same(first.GetType(), second.GetType());
    }

    [Fact]
    public void Load_MissingDll_SaysSo()
    {
        var plugin = AddUserPlugin("gone", "id", "gone");

        var problem = Assert.Throws<PluginLoadException>(() => _source.Load(plugin));

        Assert.Contains("missing", problem.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_NotADll_SaysSo()
    {
        var plugin = AddUserPlugin("text", "id", "text");
        File.WriteAllText(Path.Join(plugin.Folder, plugin.Manifest.Assembly), "text");

        Assert.Throws<PluginLoadException>(() => _source.Load(plugin));
    }

    [Fact]
    public void Load_DllWithoutAPlugin_SaysSo()
    {
        // Loaded from where it is: a loaded DLL is locked, so a copy could not be deleted after the test.
        var contract = typeof(IPlugin).Assembly.Location;
        var sample = Assert.Single(_source.Find());
        var plugin = sample with
        {
            Folder = Path.GetDirectoryName(contract)!,
            Manifest = sample.Manifest with { Assembly = Path.GetFileName(contract) },
        };

        Assert.Throws<PluginLoadException>(() => _source.Load(plugin));
    }

    // The sample's manifest with one value changed, and no DLL.
    private InstalledPlugin AddUserPlugin(string folderName, string key, string? value)
    {
        var folder = Directory.CreateDirectory(Path.Join(_paths.PluginRoot, folderName)).FullName;
        var json = JsonNode.Parse(File.ReadAllText(Path.Join(SamplePluginFolder.Root, SamplePluginFolder.Id, "plugin.json")))!;
        json[key] = value;
        json["assembly"] = key == "assembly" ? value : folderName + ".dll";
        File.WriteAllText(Path.Join(folder, "plugin.json"), json.ToJsonString());

        var manifest = new PluginManifest
        {
            Id = folderName,
            Name = folderName,
            Description = folderName,
            Version = "1",
            Assembly = folderName + ".dll",
            ApiVersion = PluginApi.Version,
        };
        return new InstalledPlugin(manifest, folder, PluginOrigin.AddedByUser);
    }
}
