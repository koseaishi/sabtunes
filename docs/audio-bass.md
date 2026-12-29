# Audio with BASS (ManagedBass)

Based on the un4seen BASS / BASSmix documentation and ManagedBass API docs. When in doubt, check `https://www.un4seen.com/doc/` for the exact function.

## Ownership

- All BASS calls live in `Sabtunes.Infrastructure/Audio`, behind `IAudioEngine`, `IOutputDevices` and `IAudioDecoder`.
- `Core` never sees BASS types, handles or error codes. Map them to its own types (`PlayerState`, `OutputProblem`).
- `BassRuntime` owns the global lifetime: `Bass.Init` for the no-sound device, the format plugins, and `Bass.Free` at the end. It is a DI singleton. Decoding streams and pulled mixers belong to the no-sound device, so they outlive any real one. The current device is per thread: call `BassRuntime.UseForDecoding()` before creating a stream.
- Native DLLs (`bass.dll`, `bassmix.dll`, `basswasapi.dll`, `bassasio.dll`, plugins) ship in the output folder, x64 only. Note the BASS license: free for non-commercial use.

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

- `SourceQueue` is a mixer in queue mode (`BASS_MIXER_QUEUE`) that joins decoding streams at the exact sample. It is itself a source of the output's mixer, which never stops (`MixerNonStop`). The queue must not have `MixerNonStop`: it would put silence between two songs.
- Do not start the next source from a `Mixtime` end sync instead. It then begins with the block that is being mixed and overlaps the end of the last song by up to a whole block.
- The next track is opened and queued well before the current one ends. A track that needs another sample rate than the device runs at is not queued: it opens the device again when its turn comes, with a short gap.
- An end sync without `Mixtime` tells when the end is *heard*. The UI changes tracks then, not when the end was mixed.
- `BassPulledOutputTests` compares the joined samples with the files bit for bit. Keep it that way.

## ReplayGain and volume

- ReplayGain is the volume of a source in the queue (linear gain = 10^(dB/20)). The mode (album / track / off) is a user setting and changes what plays at once.
- The user's volume is separate and belongs to the output. Windows output uses the channel's volume. Pulled outputs use the BASS_FX volume effect, because the other volume attributes do not slide on decoding mixers; at 1 it leaves the samples alone.
- Fades on pause and resume are short (30–100 ms) to avoid clicks.
- Untouched sound means: no ReplayGain and volume 1. `PlaybackVolume` holds the volume there, and only muting gets past it.
- Leaving the Windows mixer can be much louder, because the volume set in Windows no longer counts. `SoundOutputService` raises `LoudnessRisked` before, and the player turns its volume down.

## Seeking and position

- Seek with `BassMix.ChannelSetPosition` on the source, then drop what the output has buffered.
- Pulled mixers need `BASS_ATTRIB_MIXER_LATENCY` set to the device's latency and `MixerPositionEx`. Positions, levels and end syncs then follow what is heard. The value of the attribute in ManagedBass is out of date; use 0x15000.
- Position for the UI: poll on a `DispatcherTimer` (100–250 ms). Do not push position from BASS callbacks.

## Output

- `IAudioOutput` is an opened device with a mixer. `SharedOutput` plays through Windows; `PulledOutput` lets a device fetch the samples: `WasapiDevice` (exclusive) and `AsioDevice`. BASS's own callbacks do the fetching, so none of our code runs on the audio thread.
- Exclusive and ASIO run at the rate of the track. When the device does not take it, `SampleRates.Choose` picks the rate that loses least, and `SignalPath` says so. Never claim untouched sound without going through `SignalPath.GetChanges`.
- Opening and closing can take seconds and runs on the thread pool, one at a time. Requests that are out of date give up (`BassAudioEngine._version`).
- An ASIO driver belongs to the thread that loaded it, so BASSASIO gets one of its own, and only one driver is loaded at a time. All of that goes through `AsioDrivers`, which never unloads a driver while its settings window is open.
- Some ManagedBass property setters (`BassAsio.Rate`, `BassAsio.Unicode`) throw a `BassException` instead of returning `false`.
- `DeviceWatcher` listens to Windows. A device that is unplugged pauses the music, and nothing goes on through another one until the user presses Play. When the user picks another default device in Windows, the music follows, except with untouched sound: full volume on another device waits for Play.
- Tests that need real outputs use the no-sound device or a fake `IPullDevice`, never the speakers.

## What needs the owner's ears

Gapless transitions, clicks on seek/pause, ReplayGain loudness and device switching cannot be verified by unit tests. Any change in this area must say so and list what to listen for.
