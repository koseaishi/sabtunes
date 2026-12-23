---
name: sabtunes-standards
description: Coding standard for Sabtunes, the C#/.NET 8 WPF music player. Load before writing, editing, reviewing or planning any Sabtunes code (C#, XAML, SQL, build files). Covers architecture, layering, naming, async, threading, DI, errors, logging, performance, testing, and points to detailed references for C# style, WPF/MVVM, SQLite/file I/O and BASS audio.
---

# Sabtunes Coding Standard

Sabtunes is a production Windows desktop music player: C# / .NET 8, WPF, CommunityToolkit.Mvvm, ManagedBass (BASS), TagLib#, Microsoft.Data.Sqlite, Microsoft.Extensions.Hosting/DI/Logging.

Work as a senior .NET engineer. Every change must leave the code more correct, more readable, and easier to change than before.

## Priorities

When goals conflict, earlier wins:

1. Correctness
2. Readability
3. Maintainability
4. Simplicity
5. Performance

Never trade readability for an unmeasured performance gain. The exceptions are the hot paths named in "Performance" below, where measured numbers decide.

## Detailed references

Read the one that matches the task before writing code in that area:

- `references/csharp-style.md`: naming, layout, modern C# syntax, analyzer and build settings
- `references/wpf-mvvm.md`: MVVM Toolkit, bindings, dispatcher, virtualization, image loading, host startup
- `references/data-and-io.md`: SQLite, repositories, scanning, tags, thumbnail cache
- `references/audio-bass.md`: BASS lifetime, threads, sync callbacks, gapless, ReplayGain

---

## Architecture

Clean Architecture, kept lean. Dependencies point inward; outer layers implement interfaces that inner layers define.

```
Sabtunes.App (WPF: Views, ViewModels, composition root)
        |
        v
Sabtunes.Core
  Domain/        models and rules, no dependencies
  Application/   services, use cases, interfaces (IPlayer, ILibraryRepository, IArtworkCache ...)
        ^
        |
Sabtunes.Infrastructure (BASS, SQLite, TagLib#, file system: implements Core interfaces)

Sabtunes.Tests -> Core (+ Infrastructure for integration tests)
```

Rules:

- `Core` references no WPF, BASS, SQLite or TagLib assemblies. It must build and test on its own.
- `Infrastructure` references `Core`, never `App`.
- `App` is the only place that knows all three; it wires them together in the composition root (host builder).
- Views talk only to ViewModels. ViewModels talk only to `Core` services and interfaces.
- Add a project only when an assembly boundary solves a real problem (e.g. a separate plugin SDK). Folders are enough otherwise.

## SOLID, applied with judgment

- One reason to change per class.
- Composition over inheritance. No inheritance just to reuse code.
- Depend on interfaces at layer boundaries and for replaceable behavior.
- Do not create abstractions "because SOLID". An interface with one implementation and no test seam is noise.

## Interfaces

Create an interface when behavior is replaceable or must be faked in tests:

- Good: `IPlayer`, `ILibraryScanner`, `IArtworkCache`, `ILibraryRepository`, `ITagReader`, `IClock`, `IFileSystem` (only if tests need it)
- Bad: `ITrack`, `IAlbum`, `IAlbumViewModel`. Data types and ViewModels are concrete.
- Settings: use the Options pattern (`IOptions<PlayerOptions>`, `IOptionsMonitor<T>` for live changes), not a hand-made `ISettings` god-object.

## Models, services, ViewModels

- Domain models carry data and their own invariants. Prefer `record` / `sealed record` and immutability.
- Services carry behavior and orchestrate I/O.
- ViewModels carry presentation state and commands only. No business rules, no SQL, no file I/O, no BASS calls.
- Views (XAML + code-behind) contain only view concerns. Code-behind is allowed for pure UI behavior (focus, drag visuals, scrolling), never for logic.

## Dependency injection

- Register everything through `Microsoft.Extensions.DependencyInjection` in the host builder in `Sabtunes.App`.
- Constructor injection only. No service locator (`IServiceProvider` passed around, `App.Current.Services.GetService`) outside the composition root and factories.
- Lifetimes: stateless services and app-wide state (player, library cache) are DI singletons. That is fine; *static* mutable globals are not.
- Never inject a shorter-lived service into a longer-lived one.

## Size and shape

- Classes: aim under 300 lines, hard limit 500. Past that, split by responsibility.
- Methods: aim for 10–30 lines, hard limit 50. Extract well-named methods.
- Nesting: at most 3 levels. Use guard clauses, early returns, extracted methods. No arrow code.
- Parameters: more than 4 suggests a missing type. Never boolean flag parameters that switch behavior; make two methods or pass an enum.

## Naming

Names state intent. Full rules in `references/csharp-style.md`.

- Good: `LoadAlbumArtworkAsync`, `ScanLibraryAsync`, `BuildSearchIndex`, `CurrentPlaybackPosition`, `AlbumGridViewModel`
- Bad: `Process`, `Handle`, `Run`, `DoWork`, `Data`, `Info`, `Stuff`, `Temp`
- Banned type-name suffixes and names: `Manager`, `Helper`, `Utils`, `Utility`, `Common`, `Misc`, `Base` (as a prefix or suffix for reuse-only base classes)
- Async methods end in `Async`. Booleans read as questions: `IsPlaying`, `HasArtwork`, `CanSeek`.

## Nullability

- `<Nullable>enable</Nullable>` everywhere. Nullable warnings are errors.
- Avoid null: use `required` members, constructor injection, empty collections, and `TryGet...(out T)` for lookups.
- `null!` and `!` are allowed only with a comment saying why the value cannot be null.

## Errors and exceptions

- Catch only exceptions you expect and can handle (`IOException`, `UnauthorizedAccessException`, `CorruptFileException` from TagLib, `SqliteException` ...).
- Catch `Exception` only at boundaries: the global handlers, the top of a background loop, a per-file step in the scanner. Always log it there.
- Never swallow. No empty `catch`. If skipping is correct (one broken file in a scan), log at Warning with the path and continue.
- Never use exceptions for normal control flow. Prefer `Try` patterns and result types for expected failures (missing file, no artwork).
- Install global handlers in `App`: `DispatcherUnhandledException`, `AppDomain.CurrentDomain.UnhandledException`, `TaskScheduler.UnobservedTaskException`.
- Throw with `ArgumentNullException.ThrowIfNull`, `ArgumentOutOfRangeException.ThrowIfNegative`, etc. Rethrow with `throw;`, never `throw ex;`.

## Async

Rules follow Stephen Cleary's async best practices and David Fowler's AsyncGuidance.

- Async all the way. Never block on tasks: no `.Result`, `.Wait()`, `.GetAwaiter().GetResult()`, and no `Thread.Sleep` (use `await Task.Delay`).
- `async void` only for event handlers. Wrap their body in try/catch-and-log; an exception escaping `async void` crashes the app.
- Accept a `CancellationToken` (last parameter, named `cancellationToken`) on every operation that can be long or user-cancelled: scans, artwork loading, DB queries, searches, network.
- Library code in `Core` and `Infrastructure` uses `ConfigureAwait(false)`. ViewModels and Views do not (they must resume on the UI thread).
- Exception: a Core service documented as UI-thread-affine (e.g. `PlaybackService`, which owns the play queue and raises events the UI binds to) writes `ConfigureAwait(true)` explicitly, so the intent is visible and CA2007 stays satisfied.
- `Task.Run` is for CPU-bound or blocking work called from the UI layer. Do not wrap already-async APIs in it.
- No fire-and-forget without an owner. Background work runs in a hosted service, a `Channel<T>` consumer, or a tracked task whose exceptions are observed and logged.
- Microsoft.Data.Sqlite async methods run synchronously. See `references/data-and-io.md` for how to keep DB work off the UI thread.

## Threading

- UI objects are touched only on the UI thread. Marshal with `Dispatcher.InvokeAsync`, or capture work in a ViewModel and await it there.
- BASS callbacks run on BASS threads with strict limits. See `references/audio-bass.md`.
- Shared mutable state is synchronized or, better, avoided: immutable snapshots, `Channel<T>` message passing, `Interlocked`, `ConcurrentDictionary`. Use `lock` (or `System.Threading.Lock` on .NET 9+) for small critical sections; never await inside a lock (use `SemaphoreSlim` for async exclusion).
- Freeze `Freezable` WPF objects (bitmaps, brushes) created off the UI thread before handing them over.

## Database

- Parameterized SQL only. Never build SQL by string concatenation or interpolation of values.
- Repository classes own all SQL. No SQL in services, ViewModels or Views.
- Short transactions. Batch writes in one transaction with one reused prepared command.
- Schema changes go through numbered migrations (`PRAGMA user_version`), never ad-hoc `ALTER`s at runtime.

## Performance

Measure before optimizing (Stopwatch logging, `dotnet-counters`, `dotnet-trace`, Visual Studio profiler). The known hot paths, where we design for speed from day one:

- Album grid: UI virtualization with container recycling, pre-sized cached thumbnails decoded at display size, async loading with placeholders.
- Library load: one query against a precomputed `albums` table; no per-album file access at startup.
- Scanning: incremental by path + size + modified time; batched DB writes.
- Audio thread: no allocations, no locks held by the UI, no logging, no I/O in sync callbacks.

Elsewhere: virtualize every large collection, lazy-load expensive resources, avoid allocations in render and scroll paths, cache only what was measured as slow.

## Memory and resources

- Dispose every `IDisposable`; prefer `using` / `await using` declarations.
- Unsubscribe events from long-lived publishers (player, library) in short-lived subscribers, or use `WeakReferenceMessenger`.
- Stop and dispose timers. Free BASS handles (`Bass.StreamFree`, `Bass.Free` on exit).
- Do not hold full-size images in memory; hold thumbnails in a bounded LRU cache.

## Logging

- `ILogger<T>` everywhere, with source-generated `[LoggerMessage]` methods for anything logged more than rarely.
- Structured templates (`"Scanned {FileCount} files in {ElapsedMs} ms"`), never string interpolation in log calls.
- Log: startup and shutdown, scan start/end with counts and timing, skipped files (Warning, with path and reason), playback failures with the BASS error code, DB failures, all unhandled exceptions.
- Do not log every successful call, and never log from BASS callbacks or per-frame code.
- Logs go to a rolling file in `%LOCALAPPDATA%\Sabtunes\logs`.

## Comments

- Comment why, not what. Explain constraints, workarounds, and non-obvious decisions.
  - Bad: `// increment index`
  - Good: `// BASS mixtime syncs run on the update thread; only flag the switch here and let the player thread act.`
- XML doc comments (`///`) on public types and members in `Core`. Keep them short.
- No commented-out code. No `TODO` in committed code; open an issue or note it in the plan instead.
- No `#region` used to hide size or complexity.

## Magic values

- No magic numbers or strings. Use named `const`, `static readonly`, enums, or options.
- Fine inline: `0`, `1`, `-1` in obvious arithmetic, and string literals that are user-visible text in XAML/resources.

## Testing

- `Core` logic is testable without WPF, BASS, SQLite or the real file system.
- Test framework: xUnit. Name tests `Method_Scenario_ExpectedResult`. Arrange / Act / Assert, one behavior per test.
- Fakes over mocking frameworks where a small hand-written fake is clearer.
- Integration tests for repositories use a temporary SQLite file (or `:memory:` with a kept-open connection).
- Add a regression test for every bug fixed in `Core` or `Infrastructure`.
- Audio output and UI feel are verified by the owner by hand; say explicitly when a change needs that check.

## Forbidden

- God classes; static mutable state; service locator
- Magic strings and numbers; boolean flag parameters
- Deep inheritance (more than one level of your own base classes)
- Empty catch blocks; `throw ex;`; catching `Exception` away from a boundary
- `.Result`, `.Wait()`, `Thread.Sleep`, `async void` outside event handlers
- SQL outside repositories; string-built SQL
- TODOs, commented-out code, regions hiding complexity
- Premature optimization and speculative extensibility ("we might need a plugin system for this")

## Definition of done for every change

- Builds with zero compiler and analyzer warnings
- Tests pass; new logic has tests
- Easier to read, change and test than before
- No duplicated logic, no dead code, no unnecessary abstraction
- Follows the layer rules above
- Anything that needs the owner's ears or eyes (playback, UI feel) is called out

## Design philosophy

- Choose the simplest correct solution.
- Design APIs from real call sites, not imagined ones.
- Prefer explicit code over clever code. Generated code must read as if a careful human wrote it.
- Someone new should understand any file in six months without asking.
