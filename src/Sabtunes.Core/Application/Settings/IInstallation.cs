namespace Sabtunes.Core.Application.Settings;

/// <summary>
/// What the setup left beside the program.
/// </summary>
public interface IInstallation
{
    /// <summary>Gets an id that is new with each installation and stays with updates; empty when there is none.</summary>
    string Id { get; }
}
