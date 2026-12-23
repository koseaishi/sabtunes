using Sabtunes.Core.Application.Appearance;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core.Appearance;

public sealed class ThemeHistoryTests
{
    private readonly ManualTimeProvider _clock = new();
    private readonly ThemeHistory _history;

    public ThemeHistoryTests()
    {
        _history = new ThemeHistory(_clock);
    }

    [Fact]
    public void QuickEditsToOneParameter_MergeIntoOneStep()
    {
        var original = Theme.Default;
        var step1 = original.With(ThemeKeys.GridArtSize, "170");
        var step2 = step1.With(ThemeKeys.GridArtSize, "172");

        _history.Record(original, ThemeKeys.GridArtSize);
        _clock.Advance(TimeSpan.FromMilliseconds(200));
        _history.Record(step1, ThemeKeys.GridArtSize);

        Assert.Same(original, _history.Undo(step2));
        Assert.False(_history.CanUndo);
    }

    [Fact]
    public void EditsAfterAPause_AreSeparateSteps()
    {
        var original = Theme.Default;
        var step1 = original.With(ThemeKeys.GridArtSize, "170");

        _history.Record(original, ThemeKeys.GridArtSize);
        _clock.Advance(ThemeHistory.MergeWindow + TimeSpan.FromMilliseconds(1));
        _history.Record(step1, ThemeKeys.GridArtSize);

        Assert.Same(step1, _history.Undo(step1.With(ThemeKeys.GridArtSize, "180")));
        Assert.Same(original, _history.Undo(step1));
    }

    [Fact]
    public void EditsToDifferentParameters_AreSeparateSteps()
    {
        _history.Record(Theme.Default, ThemeKeys.GridArtSize);
        _history.Record(Theme.Default, ThemeKeys.AccentColor);

        _history.Undo(Theme.Default);

        Assert.True(_history.CanUndo);
    }

    [Fact]
    public void NullMergeKey_NeverMerges()
    {
        _history.Record(Theme.Default, null);
        _history.Record(Theme.Default, null);

        _history.Undo(Theme.Default);

        Assert.True(_history.CanUndo);
    }

    [Fact]
    public void Redo_ReturnsWhatWasUndone_AndANewEditClearsIt()
    {
        var edited = Theme.Default.With(ThemeKeys.GridArtSize, "200");
        _history.Record(Theme.Default, ThemeKeys.GridArtSize);

        var undone = _history.Undo(edited);
        Assert.Same(Theme.Default, undone);
        Assert.Same(edited, _history.Redo(Theme.Default));

        _history.Undo(edited);
        _history.Record(Theme.Default, ThemeKeys.AccentColor);
        Assert.False(_history.CanRedo);
    }

    [Fact]
    public void AfterUndo_TheNextEditDoesNotMergeIntoAnOlderStep()
    {
        _history.Record(Theme.Default, ThemeKeys.GridArtSize);
        _history.Undo(Theme.Default.With(ThemeKeys.GridArtSize, "170"));

        _history.Record(Theme.Default, ThemeKeys.GridArtSize);

        Assert.True(_history.CanUndo);
    }
}
