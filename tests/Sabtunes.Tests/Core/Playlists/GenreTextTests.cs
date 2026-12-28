using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Core.Playlists;

public sealed class GenreTextTests
{
    [Theory]
    [InlineData("J-Pop", "jpop", true)]
    [InlineData("JPop", "J-Pop", true)]
    [InlineData("Indie Rock", "metal, rock", true)]
    [InlineData("Electronic; Jazz", "jazz", true)]
    [InlineData("Rock", "", true)]
    [InlineData("Rock", " , ", true)]
    [InlineData("", "rock", false)]
    [InlineData("Rock", "jazz, folk", false)]
    public void Matches(string genre, string wanted, bool expected) => Assert.Equal(expected, GenreText.Matches(genre, wanted));

    [Theory]
    [InlineData("Hip-Hop", GenreFamily.HipHop)]
    [InlineData("ロック", GenreFamily.Rock)]
    [InlineData("東方アレンジ", GenreFamily.Touhou)]
    [InlineData("Drum & Bass", GenreFamily.Dance)]
    [InlineData("Electropop", GenreFamily.Electronic, GenreFamily.Pop)]
    [InlineData("Shoegaze; Vocaloid", GenreFamily.Shoegaze, GenreFamily.Vocaloid)]
    [InlineData("Machine")]
    public void FindFamilies(string genre, params GenreFamily[] expected) =>
        Assert.Equal(expected.Order(), GenreText.FindFamilies(genre).Order());
}
