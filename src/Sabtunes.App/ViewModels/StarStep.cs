namespace Sabtunes.App.ViewModels;

/// <summary>
/// One of a song's stars.
/// </summary>
/// <param name="Number">Which one, from 1 on.</param>
/// <param name="IsFilled">Whether the song has it.</param>
public sealed record StarStep(int Number, bool IsFilled)
{
    public string Tip => Number == 1 ? "1 star" : $"{Number} stars";
}
