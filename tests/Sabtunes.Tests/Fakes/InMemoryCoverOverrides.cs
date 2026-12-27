using Sabtunes.Core.Application.Artwork;

namespace Sabtunes.Tests.Fakes;

/// <summary>Chosen covers that are never written to disk.</summary>
internal sealed class InMemoryCoverOverrides : ICoverOverrideStore
{
    private readonly Dictionary<string, string> _byFolder = new(StringComparer.OrdinalIgnoreCase);

    public string? Find(string folder) => _byFolder.GetValueOrDefault(folder);

    public void Set(IReadOnlyCollection<string> folders, string imagePath)
    {
        foreach (var folder in folders)
        {
            _byFolder[folder] = imagePath;
        }
    }

    public void Clear(IReadOnlyCollection<string> folders)
    {
        foreach (var folder in folders)
        {
            _byFolder.Remove(folder);
        }
    }
}
