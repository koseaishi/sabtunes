using Sabtunes.Core.Application.Tags;

namespace Sabtunes.Tests.Core.Tags;

public sealed class TagTextTests
{
    [Theory]
    [InlineData(TagField.Title, "  A; B ", "A; B")]
    [InlineData(TagField.Artist, " A ;B;; ", "A; B")]
    [InlineData(TagField.Genre, "Rock", "Rock")]
    [InlineData(TagField.TrackNumber, "007", "7")]
    [InlineData(TagField.DiscNumber, "0", "")]
    [InlineData(TagField.Year, " 2024 ", "2024")]
    [InlineData(TagField.Year, "", "")]
    public void TryNormalize_ValidText_IsTidied(TagField field, string text, string expected)
    {
        Assert.True(TagText.TryNormalize(field, text, out var value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData(TagField.Year, "20245")]
    [InlineData(TagField.Year, "2024-05-01")]
    [InlineData(TagField.TrackNumber, "-1")]
    [InlineData(TagField.TrackNumber, "3/12")]
    [InlineData(TagField.DiscNumber, "99999999999")]
    public void TryNormalize_NotANumber_IsRefused(TagField field, string text) =>
        Assert.False(TagText.TryNormalize(field, text, out _));
}
