using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.Tests.Fakes;

internal sealed class InMemoryThemeStore : IThemeStore
{
    private readonly Dictionary<string, Theme> _saved = new(StringComparer.OrdinalIgnoreCase);

    public Theme? Active { get; set; }

    public int ActiveSaves { get; private set; }

    public Dictionary<string, Theme> Files { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Theme? LoadActive() => Active;

    public void SaveActive(Theme theme)
    {
        Active = theme;
        ActiveSaves++;
    }

    public IReadOnlyList<Theme> LoadAllSaved() => _saved.Values.OrderBy(theme => theme.Name, StringComparer.OrdinalIgnoreCase).ToList();

    public Theme? LoadSaved(string name) => _saved.GetValueOrDefault(name);

    public void Save(Theme theme) => _saved[theme.Name] = theme;

    public void Delete(string name) => _saved.Remove(name);

    public Theme? ReadFile(string path) => Files.GetValueOrDefault(path);

    public void WriteFile(Theme theme, string path) => Files[path] = theme;
}
