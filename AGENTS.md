# Sabtunes

Windows desktop music player: C# / .NET 8, WPF, CommunityToolkit.Mvvm, ManagedBass, TagLib#, Microsoft.Data.Sqlite.

After cloning, run `tools/Get-BassLibraries.ps1` once. It downloads the BASS native DLLs into `lib/bass/`, which is
gitignored because the BASS license does not allow redistributing them. The App build fails with a clear message until
they are there.

`tools/Get-TaggingModels.ps1` is optional. It downloads the models that hear styles, moods and instruments into
`lib/tagging/`, gitignored for the same reason (CC BY-NC-SA). Without them moods go by genre and measured sound.

## What to read

This file holds what needs judgement in every change. Before working in one of these areas, read its document too:

- `docs/csharp-style.md`: naming, layout, comments, tests, analyzer settings. For any C#.
- `docs/wpf-mvvm.md`: view models, XAML, virtualization, images, startup
- `docs/data-and-io.md`: SQLite, repositories, scanning, tags, thumbnails
- `docs/audio-bass.md`: BASS lifetime, threads, callbacks, gapless, ReplayGain

## What is checked automatically

- **The build** (`dotnet build Sabtunes.sln`): formatting, naming, nullability, unused code, one type per file, methods
  over 50 lines, blocking on tasks, SQL put together from strings, TODO comments. Every warning is an error. The rules
  are in `.editorconfig`, `Directory.Build.props` and `BannedSymbols.txt`.
- **`ConventionTests`**: which layer may use what, file length, vague type names, `Async` endings, `async void`,
  regions, suppressions without a reason.

Do not get around a rule. Suppress one only where it is wrong, with a `Justification`. A new rule that a machine can check
goes there, not into this file.

## Working on a change

- New logic has tests, and a fixed bug a test that would have caught it.
- Build and run all tests before calling something done: `dotnet test Sabtunes.sln`. Say so if any failed.
- After every change to the app, restart Sabtunes without asking, so the owner always has the new version open:
  - Close the running app through its window (`CloseMainWindow`), so it saves its session. Never force it: if it does not
    close, say so and leave it.
  - Build, then start the new version. If the build fails, start the previous version again and say so.
- Playback and UI feel are checked by the owner by hand. Say which changes need that, and what to look or listen for.

## Commits

The repository is public. Before every commit, and again before a push, check each file going in.

- Stage files by name, never with `git add -A`, `git add .` or `git commit -a`.
- Read `git diff --cached --stat` and the staged diff itself. For a push, also `git diff --stat origin/main..HEAD`.
- Every file needs a reason to be in the repository. Leave out scratch, debug and one-off test files, logs, screenshots,
  build output, personal paths and private data.
- List the added and removed files for the owner before committing. If a file is doubtful, leave it out and ask.
- Commits are authored by koseaishi only: use the configured git identity. Never add an AI as author or co-author, nor any
  "Generated with" line.

## Priorities

When goals conflict, earlier wins: correctness, readability, maintainability, simplicity, performance.

Choose the simplest correct solution, and design from real call sites, not imagined ones. Someone new should understand any
file in six months without asking.

## Architecture

Dependencies point inward; outer layers implement interfaces that inner layers define.

```
Sabtunes.App             WPF: views, view models, composition root
Sabtunes.Infrastructure  BASS, SQLite, TagLib#, files: implements Core's interfaces
Sabtunes.Core            Domain (models and rules) and Application (services, interfaces)
Sabtunes.Plugins         the contract plugins are built against; knows nothing else
Sabtunes.Plugins.*       built-in plugins; the app loads them like any other
```

- Views talk only to view models, and view models only to Core's services and interfaces.
- View models hold presentation state and commands: no business rules, SQL, file access or BASS calls.
- Code-behind is for pure view behavior such as focus, dragging and scrolling.
- Domain models carry data and their own invariants, preferably as immutable records. Services carry behavior.
- Add a project only when an assembly boundary solves a real problem. Folders are enough otherwise.

## Design

- One reason to change per class. Aim for under 300 lines a class and 10 to 30 a method, nested at most 3 levels.
- Composition over inheritance; at most one level of base classes of our own.
- An interface is for behavior that is replaced or faked in tests, or that crosses a layer. Data types and view models are
  concrete.
- More than 4 parameters suggest a missing type. No boolean parameters that switch behavior: make two methods or an enum.
- Constructor injection only. App-wide state is a DI singleton, never a mutable static. Never inject a shorter-lived
  service into a longer-lived one.
- No magic numbers or strings (`0`, `1` and `-1` are fine in plain arithmetic), no duplicated logic, no code for needs nobody has yet.

## Errors

- Catch what you expect and can handle. Catch `Exception` only at a boundary (a global handler, the top of background work,
  one file of a scan) and always log it there.
- The global handlers in `App` log whatever nobody caught. They are the last resort, not a plan.
- Never swallow an error. If skipping is right, as with one broken file, log a warning with the path and go on.
- Expected failures are not exceptions: use `TryGet...` or a result type.

## Async and threads

- Async all the way. `async void` is only for event handlers and what they call, and catches and logs everything itself.
- Whatever can take long or be cancelled takes a `CancellationToken cancellationToken` as its last parameter.
- Core and Infrastructure use `ConfigureAwait(false)`; view models and views do not. A Core service that belongs to the UI
  thread, such as `PlaybackService`, writes `ConfigureAwait(true)` to show it.
- `Task.Run` is for blocking or CPU-heavy work called from the UI layer. Microsoft.Data.Sqlite's async methods block too.
- Background work has an owner that sees its exceptions: a hosted service, a channel's consumer or a tracked task.
- Touch UI objects only on the UI thread, and freeze bitmaps and brushes made elsewhere before handing them over.
- Avoid shared mutable state: prefer immutable snapshots and channels. Never await inside a lock.
- BASS callbacks run on BASS's own threads under strict limits: `docs/audio-bass.md`.

## Resources and speed

- Dispose what is disposable, stop timers, and free BASS handles.
- Short-lived subscribers unsubscribe from long-lived publishers, or use `WeakReferenceMessenger`.
- No allocations in rendering and scrolling where they can be avoided. Cache only what was measured as slow.
- Measure before optimizing. Designed for speed from the start are only the album grid, loading the library, scanning, and
  the audio thread (no allocations, locks, logging or I/O there).
- Virtualize every large collection, and keep only thumbnails in memory, never full-size images.

## Logging

- `ILogger<T>` with source-generated `[LoggerMessage]` methods. Logs go to `%LOCALAPPDATA%\Sabtunes\logs`.
- Log startup and shutdown, scans with counts and timing, skipped files with the reason, and playback, database and unhandled
  errors. Not every success, and nothing per frame or from BASS callbacks.
