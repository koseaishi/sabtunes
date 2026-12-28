using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Sabtunes.Core.Application.Tagging;

namespace Sabtunes.Infrastructure.Tagging;

/// <summary>
/// The tag models of Essentia, run on the processor. They are optional: tools/Get-TaggingModels.ps1 fetches them.
/// </summary>
internal sealed partial class OnnxTagModel : ITagModel, IDisposable
{
    // What the first model passes on to the others for each patch.
    private const int EmbeddingSize = 1280;

    private readonly string _folder;
    private readonly ILogger<OnnxTagModel> _logger;
    private readonly Lazy<IReadOnlyList<SongTag>> _tags;
    private readonly object _gate = new();

    // Freed only when no song is being scored: the native code would crash the app otherwise.
    private TaggingSessions? _sessions;
    private int _scoringCount;
    private bool _hasFailed;
    private bool _isDisposed;

    /// <summary>Uses the models of a folder. They are loaded when the first song is scored.</summary>
    /// <param name="paths">Knows the folder.</param>
    /// <param name="logger">The logger.</param>
    public OnnxTagModel(StoragePaths paths, ILogger<OnnxTagModel> logger)
    {
        _folder = paths.TaggingModels;
        _logger = logger;
        _tags = new(ReadTags);
    }

    public IReadOnlyList<SongTag> Tags => Volatile.Read(ref _hasFailed) ? [] : _tags.Value;

    public float[] Score(float[] patches)
    {
        ArgumentNullException.ThrowIfNull(patches);

        var sessions = BeginScoring();
        try
        {
            return Score(patches, sessions);
        }
        finally
        {
            EndScoring();
        }
    }

    public void Unload()
    {
        lock (_gate)
        {
            WaitForScoring();
            _sessions?.Dispose();
            _sessions = null;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _isDisposed = true;
        }

        Unload();
    }

    private static float[] Score(float[] patches, TaggingSessions sessions)
    {
        var count = patches.Length / (TagModelInput.PatchLength * TagModelInput.BandCount);
        var input = new DenseTensor<float>(patches, [count, TagModelInput.PatchLength, TagModelInput.BandCount]);
        using var heard = Run(sessions.Styles, input);
        var outputs = heard.Select(output => output.AsTensor<float>()).ToList();
        var embeddings = outputs.Single(output => output.Dimensions[^1] == EmbeddingSize).ToDenseTensor();
        var styles = outputs.Single(output => output.Dimensions[^1] != EmbeddingSize);
        return [.. Average(styles), .. ScoreFrom(embeddings, sessions.Moods), .. ScoreFrom(embeddings, sessions.Instruments)];
    }

    private static IDisposableReadOnlyCollection<DisposableNamedOnnxValue> Run(InferenceSession session, DenseTensor<float> input) =>
        session.Run([NamedOnnxValue.CreateFromTensor(session.InputNames[0], input)]);

    private static float[] ScoreFrom(DenseTensor<float> embeddings, InferenceSession session)
    {
        using var outputs = Run(session, embeddings);
        return Average(outputs[0].AsTensor<float>());
    }

    private static float[] Average(Tensor<float> scores)
    {
        var (count, size) = (scores.Dimensions[0], scores.Dimensions[1]);
        return Enumerable.Range(0, size)
            .Select(tag => Enumerable.Range(0, count).Average(patch => scores[patch, tag]))
            .ToArray();
    }

    private TaggingSessions BeginScoring()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            _sessions ??= Load();
            _scoringCount++;
            return _sessions;
        }
    }

    private void EndScoring()
    {
        lock (_gate)
        {
            _scoringCount--;
            Monitor.PulseAll(_gate);
        }
    }

    // A song takes less than a tenth of a second.
    private void WaitForScoring()
    {
        while (_scoringCount > 0)
        {
            Monitor.Wait(_gate);
        }
    }

    private TaggingSessions Load()
    {
        try
        {
            return TaggingSessions.Load(_folder);
        }
        catch (Exception)
        {
            // From now on it is as if there were no models, and playlists go by genres and measured sound.
            Volatile.Write(ref _hasFailed, true);
            throw;
        }
    }

    private IReadOnlyList<SongTag> ReadTags()
    {
        if (!TaggingSessions.AreIn(_folder))
        {
            LogNotInstalled(_folder);
            return [];
        }

        try
        {
            var tags = TaggingSessions.ReadTags(_folder);
            LogFound(tags.Count);
            return tags;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            LogNotRead(ex);
            return [];
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "No tag models in {Folder}: moods go by genre and measured sound")]
    private partial void LogNotInstalled(string folder);

    [LoggerMessage(Level = LogLevel.Information, Message = "The tag models know {Count} tags")]
    private partial void LogFound(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not read what the tag models know")]
    private partial void LogNotRead(Exception exception);
}
