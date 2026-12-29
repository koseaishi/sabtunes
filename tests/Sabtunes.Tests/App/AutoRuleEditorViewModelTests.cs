using Sabtunes.App.ViewModels;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.App;

public sealed class AutoRuleEditorViewModelTests
{
    private readonly AutoRuleEditorViewModel _editor = new();

    [Fact]
    public void PickingAMood_MakesItAMix()
    {
        _editor.Load(new AutoPlaylistRule { AddedWithinDays = 30 });

        _editor.Mood = AutoRuleEditorViewModel.MoodChoices.Single(choice => choice.Value == SongMood.Energetic);

        Assert.Equal(AutoPlaylistOrder.Mix, _editor.ToRule().Order);
    }

    [Theory]
    [InlineData(AutoPlaylistOrder.RecentlyAdded)]
    [InlineData(AutoPlaylistOrder.MostPlayed)]
    public void Load_KeepsTheOrderChosenForAMood(AutoPlaylistOrder order)
    {
        var rule = new AutoPlaylistRule { Mood = SongMood.Chill, Order = order };

        _editor.Load(rule);

        Assert.Equal(rule, _editor.ToRule());
    }

    [Fact]
    public void Formats_LoadAndComeBack()
    {
        var rule = new AutoPlaylistRule { Formats = AudioFormats.Flac24, Order = AutoPlaylistOrder.Format };

        _editor.Load(rule);

        Assert.Equal("FLAC 24-bit", _editor.Formats.Label);
        Assert.Equal(rule, _editor.ToRule());
    }
}
