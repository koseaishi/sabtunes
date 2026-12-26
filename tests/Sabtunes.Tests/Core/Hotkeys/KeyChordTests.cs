using Sabtunes.Core.Application.Hotkeys;

namespace Sabtunes.Tests.Core.Hotkeys;

public sealed class KeyChordTests
{
    [Theory]
    [InlineData("Space", "Space")]
    [InlineData("ctrl+Right", "Ctrl+Right")]
    [InlineData("Shift+Alt+Ctrl+Win+OemPlus", "Win+Ctrl+Alt+Shift+OemPlus")]
    public void Parse_KeyCombination_IsWrittenInOneOrder(string text, string expected) =>
        Assert.Equal(expected, KeyChord.Parse(text)?.ToString());

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Ctrl+")]
    [InlineData("Hyper+A")]
    public void Parse_NoKeyCombination_ReturnsNull(string? text) => Assert.Null(KeyChord.Parse(text));

    [Theory]
    [InlineData("A", false)]
    [InlineData("Shift+A", false)]
    [InlineData("Right", false)]
    [InlineData("F", false)]
    [InlineData("F9", true)]
    [InlineData("MediaStop", true)]
    [InlineData("Ctrl+Alt+Right", true)]
    [InlineData("Win+A", true)]
    [InlineData("Ctrl+C", false)]
    [InlineData("Ctrl+Shift+N", true)]
    public void IsUsableAnywhere_OnlyWithoutTakingOrdinaryKeys(string keys, bool expected) =>
        Assert.Equal(expected, KeyChord.Parse(keys)!.IsUsableAnywhere);

    [Theory]
    [InlineData("Space", true)]
    [InlineData("Shift+D1", true)]
    [InlineData("Ctrl+Left", true)]
    [InlineData("Ctrl+Shift+Left", true)]
    [InlineData("Ctrl+Alt+E", true)]
    [InlineData("Ctrl+Alt+Left", false)]
    [InlineData("Ctrl+F", false)]
    [InlineData("Alt+Left", false)]
    [InlineData("F5", false)]
    public void BelongsToTextBox_TypingAndEditingKeys(string keys, bool expected) =>
        Assert.Equal(expected, KeyChord.Parse(keys)!.BelongsToTextBox);
}
