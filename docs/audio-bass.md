# Audio with BASS (ManagedBass)

Based on the un4seen BASS / BASSmix documentation and ManagedBass API docs. When in doubt, check `https://www.un4seen.com/doc/` for the exact function.

## Ownership

- All BASS calls live in `Sabtunes.Infrastructure/Audio`, behind `IPlayer` (and smaller interfaces if needed, e.g. `IOutputDeviceProvider`).
- `Core` never sees BASS types, handles or error codes. Map them to domain types (`PlaybackState`, `PlaybackError`).
- One class owns BASS global lifetime: `Bass.Init` at startup, plugin loading (`Bass.PluginLoad` for bassflac, bassopus, bass_aac/bassalac, bassape ...), and `Bass.Free` on shutdown. It is a DI singleton.
- Native DLLs (`bass.dll`, `bassmix.dll`, plugins) ship in the output folder, x64 only. Note the BASS license: free for non-commercial use.

## Error handling

- Every BASS call that can fail is checked. On failure read `Bass.LastError` and turn it into a logged, typed error with the file path. Never ignore a `false` / `0` return.
- A file that will not open is skipped with a user-visible notice and a Warning log; playback continues with the next track.

## Threads and callbacks

- BASS runs its own update and sync threads. Callbacks (`SyncProcedure`, `StreamProcedure`, DSP procedures) run on those threads, never the UI thread.
- Normal syncs share one sync thread: a slow callback delays every other sync and attribute slides (fades).
- `Mixtime` syncs run immediately on the thread that triggered them (usually the update thread) and carry the same restrictions as stream callbacks: no blocking, no I/O, no locks the UI may hold, no logging, no allocations, no UI access. Do not call `ChannelSetSync` on the same channel from inside one.
- Pattern: the callback only records what happened (set a flag, write to a `Channel<T>`, `Interlocked` exchange) and returns. A player-owned worker or the dispatcher does the actual work.
- Keep delegates passed to BASS in fields for the lifetime of the sync. A delegate collected by the GC while BASS still holds the pointer crashes the process.

## Gapless playback

- Use a BASSmix mixer stream (`BassMix.CreateMixerStream`) as the single output channel. Tracks are decoding streams (`BassFlags.Decode | BassFlags.Float`) added as mixer sources.
- Before the current source ends, have the next track's decoding stream opened and ready (pre-open on a background thread a few seconds before the end).
- Use a mixer sync on the current source (`BassMix.ChannelSetSync` with `SyncFlags.End | SyncFlags.Mixtime`; mixer syncs are not automatically mixtime, so pass the flag explicitly). In the callback, add the pre-opened next source to the mixer (`BassMix.MixerAddChannel`) and signal the player. Nothing else.
- Use the same output sample rate for the mixer regardless of source; let BASSmix resample.
- Track change notifications to the UI come from the player worker after the switch, not from the callback.

## ReplayGain and volume

- Apply ReplayGain as a per-source volume (`ChannelAttribute.Volume` on the mixer source, linear gain = 10^(dB/20)) or a `BassFx` volume effect; clamp to avoid clipping using the stored peak when available.
- Mode (off / track / album) and preamp come from options.
- User volume is separate from ReplayGain: set it on the mixer/output, so changing it never touches per-track gain.
- Fades (pause/stop/seek) use `Bass.ChannelSlideAttribute`, short (30–100 ms) to avoid clicks.

## Seeking and position

- Seek with `Bass.ChannelSetPosition` on the source in bytes from `ChannelSeconds2Bytes`. For mixer sources use `BassMix.ChannelSetPosition` and reset the mixer buffer to avoid a stale tail.
- Position for the UI: poll on a `DispatcherTimer` (100–250 ms). Do not push position from BASS callbacks.

## Output

- Default: BASS default device output (DirectSound/WASAPI-shared via BASS). Exclusive WASAPI (BASSWASAPI) and ASIO (BASSASIO) are later features behind the same `IPlayer` contract.
- Device changes (unplugged headphones) are detected and handled: pause, log, let the owner pick a device.

## What needs the owner's ears

Gapless transitions, clicks on seek/pause, ReplayGain loudness and device switching cannot be verified by unit tests. Any change in this area must say so and list what to listen for.
