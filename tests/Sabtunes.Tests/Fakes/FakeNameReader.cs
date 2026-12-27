using Sabtunes.Core.Application.Library;

namespace Sabtunes.Tests.Fakes;

/// <summary>
/// Knows only the readings it was given, and remembers what it was asked.
/// </summary>
internal sealed class FakeNameReader : INameReader
{
    public Dictionary<string, string> Readings { get; } = [];

    /// <summary>Gets or sets what happens before each answer.</summary>
    public Action? Asking { get; set; }

    public List<string> Asked { get; } = [];

    public Task<IReadOnlyDictionary<string, string>> ReadAsync(IReadOnlyCollection<string> names, CancellationToken cancellationToken)
    {
        Asking?.Invoke();
        cancellationToken.ThrowIfCancellationRequested();
        Asked.AddRange(names);
        return Task.FromResult<IReadOnlyDictionary<string, string>>(
            names.Where(Readings.ContainsKey).ToDictionary(name => name, name => Readings[name]));
    }
}
