# Data, files and the library

## SQLite (Microsoft.Data.Sqlite)

From Microsoft's Microsoft.Data.Sqlite docs (bulk insert, async, transactions):

- Database file: `%APPDATA%\Sabtunes\library.db`.
- On open, set:
  - `PRAGMA journal_mode = WAL;` (better concurrency: readers continue during a write)
  - `PRAGMA synchronous = NORMAL;` (safe with WAL, much faster writes)
  - `PRAGMA foreign_keys = ON;`
  - `PRAGMA busy_timeout = 5000;`
- Do not use `Cache=Shared` with WAL.
- Connection pooling is on by default (6.0+). Open late, dispose early: one `SqliteConnection` per unit of work, inside `using`.
- `SqliteConnection`, `SqliteCommand` and `SqliteDataReader` are not thread-safe. Never share one across threads.
- Async ADO.NET methods (`ExecuteReaderAsync`, etc.) run synchronously in Microsoft.Data.Sqlite. So repository interfaces are honestly synchronous (documented as blocking), and callers run them off the UI thread: background services, or the ViewModel wraps the call in `Task.Run`. Do not wrap them in fake `Task` signatures.
- Bulk writes (scanner): one transaction, one prepared command with parameters created once, update parameter `.Value` per row, `ExecuteNonQuery` per row. Commit in batches of about 500–2000 rows so the UI can read in between.
- Reads for the UI: select only the columns needed. Album grid query reads only the `albums` table.
- Schema versioning: `PRAGMA user_version` + numbered migration scripts embedded as resources, run in order at startup inside a transaction.
- Do not pull in an ORM (EF Core) unless we decide to; plain parameterized SQL in repositories is the default. Dapper is acceptable if mapping code becomes repetitive.

### Core tables (starting point)

- `tracks(id, path UNIQUE, size, modified_utc, album_id, title, artist, album_artist, album, disc, track_no, year, genre, duration_ms, replaygain_track_db, replaygain_album_db, ...)`
- `albums(id, key UNIQUE, album_artist, title, year, track_count, artwork_hash, artwork_changed_utc, date_added_utc)`
- Indexes on everything used in `WHERE`, `ORDER BY` or joins (`tracks.album_id`, `albums.album_artist`, `albums.year`).
- Store times as UTC ticks or ISO-8601 text, consistently. Never local time.

## Repositories

- One repository per aggregate: `TrackRepository`, `AlbumRepository`, `PlaylistRepository`. They implement Core interfaces.
- Repositories own all SQL as `const string` fields or embedded `.sql` resources.
- Map rows to domain records in one private method per type. Read columns by ordinal after resolving them once (`reader.GetOrdinal`) in hot loops.
- No business rules in repositories (e.g. how album keys are formed lives in Core).

## Library scanning

- Walk folders with `Directory.EnumerateFiles(root, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System })`. Filter by a known set of audio extensions (case-insensitive).
- Incremental: compare path + size + last-write time against the DB; only re-read tags for new or changed files; delete rows for files that disappeared.
- Pipeline: enumerate on one task, read tags on a small worker pool (`Parallel.ForEachAsync` with `MaxDegreeOfParallelism` ~ 2–4; disks, especially HDDs, do not like more), write to the DB on one writer through a `Channel<T>`.
- One bad file never stops a scan: catch the expected exceptions per file (`IOException`, `UnauthorizedAccessException`, `TagLib.CorruptFileException`, `TagLib.UnsupportedFormatException`), log Warning with path, continue.
- Report progress through `IProgress<ScanProgress>`, throttled.
- Support cancellation at every stage.
- Watch for changes with `FileSystemWatcher`, debounced (e.g. 2 s quiet period), feeding the same incremental pipeline. Watchers miss events; a full incremental rescan on startup is the safety net.
- Paths: store full normalized paths (`Path.GetFullPath`). Compare with `StringComparer.OrdinalIgnoreCase` on Windows. Support long paths.

## Tags (TagLib#)

- Open with `TagLib.File.Create(path)` inside `using`; read only what is needed.
- Album artist falls back to artist when empty. Disc/track numbers default to 0, never null.
- Trim strings; treat whitespace-only as empty.
- ReplayGain: read from `REPLAYGAIN_TRACK_GAIN` / `REPLAYGAIN_ALBUM_GAIN` (Xiph comments, APE, ID3 TXXX) and the MP4 `----:com.apple.iTunes:replaygain_*` atoms. Parse with `CultureInfo.InvariantCulture`.
- Writing tags (later): write to a temp copy and replace, or rely on TagLib's save, but never while the file is playing. Preserve modification time only if the owner wants that behavior.

## Album key and thumbnail cache

- Album key (Core rule): normalized album artist + `\u001F` + normalized album title (trimmed, case-folded with `ToUpperInvariant`). Compilations use "Various Artists" as album artist when the compilation flag is set.
- Thumbnail path: `%APPDATA%\Sabtunes\thumbs\<xx>\<hash>.jpg`
  - `<hash>` = first 40 lowercase hex chars of the SHA-256 of the album key (UTF-8), `<xx>` = first 2 hex chars. (SHA-256 rather than SHA-1 so the security analyzer has nothing to flag.)
  - The path is derived, never stored.
- Artwork source order: embedded front cover, then `cover.*`, `folder.*`, `front.*` in the album folder.
- Generate once per album: decode, resize to 200 px wide (high-quality scaling), encode JPEG quality ~85, write to a temp file in the same folder, then `File.Move(temp, final, overwrite: true)` so readers never see a half-written file.
- Regenerate when `albums.artwork_changed_utc` changes (artwork file mtime or embedded-art hash differs).
- Missing artwork: store nothing; the UI shows the placeholder. Do not write empty files.
- Never block the UI on thumbnail generation; it runs in a background service, lowest priority, after the scan commits.

## The Last.fm key

- The API account of Sabtunes is in `lib/lastfm/app.json`: `{ "apiKey": "…", "secret": "…" }`. It is gitignored and must never be committed: the repository is public.
- When the file is there, the build puts it into `Sabtunes.Infrastructure.dll` and users only press Connect. Without it they enter an API key of their own. After removing the file, build once with `--no-incremental`.
- It can be read out of the built app, so treat it as an identification, not as a secret that protects anything.

## Files in general

- Use `Path.Combine` / `Path.Join`, never string concatenation for paths.
- App data locations come from `Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData / LocalApplicationData)` once, exposed through options.
- Write settings and other small files atomically (temp + move).
- Text files are UTF-8 without BOM.
