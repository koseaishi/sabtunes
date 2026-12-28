# C# style

The build enforces formatting, name casing, file-scoped namespaces, braces, `using` placement, one type per file and sealed
internal types. This is the rest. Where it is silent, follow the dotnet/runtime C# coding style.

## Naming

- Names state intent: `LoadAlbumArtworkAsync`, `CurrentPlaybackPosition`, `AlbumGridViewModel`. Not `Process`, `Handle`, `Run`,
  `DoWork`, `Data`, `Info`, `Temp`.
- Booleans read as questions: `IsPlaying`, `HasArtwork`, `CanSeek`.
- Acronyms: two letters stay upper (`IO`, `UI`), longer become PascalCase (`Sql`, `Xml`, `Bass`, `Mp3`). `Id` and `Ok`, not `ID`/`OK`.
- No Hungarian notation, and no abbreviations except universally known ones (`Id`, `Url`; not `Db`, but `Database`).
- Exceptions end in `Exception`, event args in `EventArgs`, attributes in `Attribute`, options in `Options`.
- Events are verbs or verb phrases: `TrackChanged`, `ScanCompleted`. Raise via `OnTrackChanged`.
- Domain vocabulary is fixed: `Track`, `Album`, `Artist`, `AlbumArtist`, `Playlist`, `Queue`, `Library`, `Artwork`, `Thumbnail`.
  Do not invent synonyms (`Song`, `Record`) as type names.

## Layout

- `using` directives are sorted, `System.*` first. `dotnet format` does it; the build does not notice.
- Namespaces match the folder: `namespace Sabtunes.Core.Application.Library;`
- Member order: constants, static fields, instance fields, constructors, properties, events, public methods, internal,
  protected, private methods. Nested types last.
- Types are `sealed` unless designed for inheritance. Members are `private` unless needed wider. `internal` by default in
  Infrastructure; public only what `App` must see.
- One statement and one declaration per line. Lines stay under about 120 characters.
- `var` for every local whose type the compiler can infer. The build checks it.
- String interpolation for building text, `StringBuilder` in loops, never `+` in a loop.
- `nameof(...)` instead of string literals for member names.

## Comments

- Say why, not what: constraints, workarounds, decisions that are not obvious.
  - Bad: `// increment index`
  - Good: `// BASS mixtime syncs run on the update thread; only flag the switch here and let the player thread act.`
- Short XML doc comments on public types and members in Core.
- No commented-out code. What is left to do goes to the owner, not into a comment.

## Nullability

- Avoid null: `required` members, constructor injection, empty collections, `TryGet...(out T)` for lookups.
- `!` only with a comment that says why the value cannot be null.

## Modern C# (use when it is clearer)

- `required` and `init` members for models.
- `record` / `sealed record` for immutable data; `record struct` for small value types (`ReplayGain`, `TrackPosition`).
- Pattern matching and switch expressions instead of `if`/`else` chains on type or value.
- Collection expressions `[]` for literals and empty collections.
- Target-typed `new()` when the type is on the left.
- Primary constructors: fine for DI-only services where parameters are just captured; use explicit fields when you need `readonly` guarantees or validation. Never mix primary-constructor capture and a same-named field.
- `TimeSpan` for durations, never raw `int` milliseconds in APIs.
- `ArgumentNullException.ThrowIfNull(x)` and friends for guards.
- Settings passed to services: the Options pattern (`IOptions<PlayerOptions>`), not one settings object for everything.
- LINQ for clarity in non-hot code; plain loops in hot paths (scanning inner loop, render paths).

Do not use new syntax just because it exists.

## Example service shape

```csharp
namespace Sabtunes.Core.Application.Library;

public sealed class LibraryScanService
{
    private readonly ILibraryScanner _scanner;
    private readonly ILibraryRepository _repository;
    private readonly ILogger<LibraryScanService> _logger;

    public LibraryScanService(
        ILibraryScanner scanner,
        ILibraryRepository repository,
        ILogger<LibraryScanService> logger)
    {
        _scanner = scanner;
        _repository = repository;
        _logger = logger;
    }

    public async Task<ScanResult> ScanAsync(IReadOnlyList<string> roots, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(roots);

        if (roots.Count == 0)
        {
            return ScanResult.Empty;
        }

        // ...
    }
}
```

## Tests

- Core logic is testable without WPF, BASS, SQLite or the real file system.
- xUnit, named `Method_Scenario_ExpectedResult`. Arrange, act, assert; one behavior per test.
- Small hand-written fakes rather than a mocking framework.
- Repository tests use a temporary SQLite file, or `:memory:` with a connection kept open.
- Every bug fixed in Core or Infrastructure gets a regression test.

## Build and analyzer settings

- Shared settings are in `Directory.Build.props`, rules in `.editorconfig`, forbidden calls in `BannedSymbols.txt`.
- `IDE*` rules only run in a build because of `EnforceCodeStyleInBuild`, and each needs a severity in `.editorconfig`.
- With `AnalysisMode` set, bulk severities for a whole category are ignored. Tune rules one at a time.
- Missing XML docs (`CS1591`) are allowed in App, plugins and tests.
- `dotnet format` fixes most formatting, unused usings and their order.
