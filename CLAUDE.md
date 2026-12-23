# Sabtunes

Windows desktop music player: C# / .NET 8, WPF, CommunityToolkit.Mvvm, ManagedBass, TagLib#, Microsoft.Data.Sqlite.

Setup after cloning: run `tools/Get-BassLibraries.ps1` once. It downloads the BASS native DLLs into `lib/bass/`, which is gitignored because the BASS license does not allow redistributing them here. The App build fails with a clear message until they are present.

- Before writing, editing or reviewing any code here, load the `sabtunes-standards` skill (`.claude/skills/sabtunes-standards/`).
- After finishing a feature or fix, run the `sabtunes-reviewer` agent on the change and address its must-fix findings before reporting done.
- Commits are authored by koseaishi only: use the configured git identity and never add Claude as author or co-author, nor any "Generated with" line.
- Playback and UI feel are verified by the owner by hand; say which changes need that.
