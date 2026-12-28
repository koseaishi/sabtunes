namespace Sabtunes.App.ViewModels;

/// <summary>
/// A row that can be found again after its list was filled anew.
/// </summary>
public interface IKeyedRow
{
    /// <summary>Gets what is equal for the same row before and after, and different for all others.</summary>
    PlaylistRowKey Key { get; }
}
