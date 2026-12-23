# C# style and build settings

Based on Microsoft's C# coding conventions (adopted from the .NET runtime / Roslyn style), the .NET Framework Design Guidelines, and .NET code-analysis docs. Where this file is silent, follow the dotnet/runtime C# coding style.

## Naming

- `PascalCase`: types, namespaces, methods, properties, events, constants, enum members, public fields (avoid public fields).
- `camelCase`: parameters and locals.
- `_camelCase`: private and internal instance fields. `s_camelCase` is not used; prefer avoiding static fields.
- Interfaces start with `I`: `IArtworkCache`. Type parameters start with `T`: `TItem`, `TResult`.
- Acronyms: two letters stay upper (`IO`, `UI`), longer become PascalCase (`Sql`, `Xml`, `Bass`, `Mp3`). `Id` and `Ok`, not `ID`/`OK`.
- No underscores between words, no Hungarian notation, no abbreviations except universally known ones (`Id`, `Url`, `Db` is not allowed: `Database`).
- Exceptions end in `Exception`, event args in `EventArgs`, attributes in `Attribute`, options in `Options`.
- Events are verbs/verb phrases: `TrackChanged`, `ScanCompleted`. Raise via `OnTrackChanged`.
- Domain vocabulary is fixed: `Track`, `Album`, `Artist`, `AlbumArtist`, `Playlist`, `Queue`, `Library`, `Artwork`, `Thumbnail`. Do not invent synonyms (`Song`, `Record`, `Cover` as a type name).

## File and type layout

- One top-level type per file; file name equals type name.
- File-scoped namespaces matching the folder: `namespace Sabtunes.Core.Application.Library;`
- `using` directives outside the namespace, `System.*` first, sorted. Global usings only for `System`, `System.Collections.Generic`, `System.Linq`, `System.Threading`, `System.Threading.Tasks` (via `ImplicitUsings`).
- Member order: constants, static fields, instance fields, constructors, properties, events, public methods, internal, protected, private methods. Nested types last.
- Types are `sealed` unless designed for inheritance. Members are `private` unless needed wider. `internal` by default in Infrastructure; public only what `App` must see.

## Formatting

- 4 spaces, no tabs. Allman braces (brace on its own line).
- Always use braces, even for single-line `if`.
- One statement per line, one declaration per line.
- Line length soft limit 120.
- `var` when the type is obvious from the right-hand side (`var albums = new List<Album>();`), explicit type otherwise.
- Use language keywords (`string`, `int`), not `String`, `Int32`.
- String interpolation for building text; `StringBuilder` in loops; never `+` in a loop.
- Use `nameof(...)` instead of string literals for member names.

## Modern C# (use when it is clearer)

- File-scoped namespaces: always.
- `required` and `init` members for models.
- `record` / `sealed record` for immutable data; `record struct` for small value types (`ReplayGain`, `TrackPosition`).
- Pattern matching and switch expressions instead of `if`/`else` chains on type or value.
- Collection expressions `[]` for literals and empty collections.
- Target-typed `new()` when the type is on the left.
- Primary constructors: fine for DI-only services where parameters are just captured; use explicit fields when you need `readonly` guarantees or validation. Never mix primary-constructor capture and a same-named field.
- `TimeSpan` for durations, never raw `int` milliseconds in APIs.
- `ArgumentNullException.ThrowIfNull(x)` and friends for guards.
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

## Build settings

Put these in `Directory.Build.props` at the solution root so every project shares them:

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <AnalysisLevel>latest</AnalysisLevel>
    <AnalysisMode>Recommended</AnalysisMode>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
    <GenerateDocumentationFile>true</GenerateDocumentationFile>
  </PropertyGroup>
</Project>
```

WPF projects override `TargetFramework` with `net8.0-windows` and add `<UseWPF>true</UseWPF>`.

Notes from the .NET code-analysis docs:

- Code-style (`IDE*`) rules do not run on command-line builds unless `EnforceCodeStyleInBuild` is true, and each rule needs a severity in `.editorconfig`.
- With `AnalysisMode` set, category-wide bulk settings in `.editorconfig` are ignored. Tune rules one at a time (`dotnet_diagnostic.CA1062.severity = none`).
- Suppress a rule only with a justification: `[SuppressMessage("...", "CA....", Justification = "...")]` or a commented `.editorconfig` line. Never `#pragma warning disable` without a comment.
- `CS1591` (missing XML docs) may be set to `none` for `App` and `Tests`.

Keep an `.editorconfig` at the root that encodes the formatting rules above (start from the dotnet/runtime one) and run `dotnet format --verify-no-changes` before committing.
