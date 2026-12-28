using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Infrastructure;
using Sabtunes.Infrastructure.Tagging;

namespace Sabtunes.Tests.Infrastructure;

/// <summary>Without the real models, which are not part of the repository.</summary>
public sealed class OnnxTagModelTests : IDisposable
{
    private static readonly string[] Names = ["styles", "moods", "instruments"];

    private readonly TemporaryDirectory _directory = new();
    private readonly OnnxTagModel _model;

    public OnnxTagModelTests() =>
        _model = new OnnxTagModel(new StoragePaths(_directory.Path) { TaggingModels = _directory.Path }, NullLogger<OnnxTagModel>.Instance);

    public void Dispose()
    {
        _model.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public void Tags_NoModels_KnowsNone() => Assert.Empty(_model.Tags);

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("{ damaged")]
    public void Tags_DamagedDescription_KnowsNone(string description)
    {
        Install(description);

        Assert.Empty(_model.Tags);
    }

    [Fact]
    public void Score_DamagedModel_FailsOnceAndThenKnowsNoTags()
    {
        Install("""{ "classes": ["Rock---Shoegaze", "electricguitar"] }""");
        Assert.Equal(["Shoegaze", "electricguitar"], _model.Tags.Take(2).Select(tag => tag.Name));
        Assert.Equal("electric guitar", _model.Tags[^1].Name);

        Assert.ThrowsAny<Exception>(() => _model.Score([]));

        Assert.Empty(_model.Tags);
    }

    [Fact]
    public void Score_AfterDispose_IsRefused()
    {
        _model.Dispose();

        Assert.Throws<ObjectDisposedException>(() => _model.Score([]));
    }

    private void Install(string description)
    {
        foreach (var name in Names)
        {
            File.WriteAllText(Path.Join(_directory.Path, name + ".onnx"), "damaged");
            File.WriteAllText(Path.Join(_directory.Path, name + ".json"), description);
        }
    }
}
