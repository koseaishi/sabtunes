# Sabtunes

Windows desktop music player: C# / .NET 8, WPF, CommunityToolkit.Mvvm, ManagedBass, TagLib#, Microsoft.Data.Sqlite.

Setup after cloning: run `tools/Get-BassLibraries.ps1` once. It downloads the BASS native DLLs into `lib/bass/`, which is gitignored because the BASS license does not allow redistributing them here. The App build fails with a clear message until they are present.

- Before writing, editing or reviewing any code here, load the `sabtunes-standards` skill (`.claude/skills/sabtunes-standards/`).
- After finishing a feature or fix, run the `sabtunes-reviewer` agent on the change and address its must-fix findings before reporting done.
- Before every commit, and again before a push, check each file going in. The repository is public.
  - Stage files by name, never with `git add -A`, `git add .` or `git commit -a`.
  - Read `git diff --cached --stat` and the staged diff itself. For a push, also `git diff --stat origin/main..HEAD`.
  - Every file needs a reason to be in the repository. Leave out scratch, debug and one-off test files, logs, screenshots, build output, personal paths and private data.
  - List the added and removed files for the owner before committing. If a file is doubtful, leave it out and ask.
- Commits are authored by koseaishi only: use the configured git identity and never add Claude as author or co-author, nor any "Generated with" line.
- After every change to the app, restart Sabtunes without asking, so the owner always has the new version open:
  - Close the running app through its window (`CloseMainWindow`), so it saves its session. Never force it: if it does not close, say so and leave it.
  - Build, then start the new version. If the build fails, start the previous version again and say so.
- Playback and UI feel are verified by the owner by hand; say which changes need that.
