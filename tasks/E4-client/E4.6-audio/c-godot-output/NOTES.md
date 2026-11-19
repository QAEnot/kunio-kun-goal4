# E4.6.c notes

## Files
- `godot/Scripts/Audio/ApuPlayer.cs` (+ `.uid`): `Node` with an `AudioStreamPlayer` + `AudioStreamGenerator`
  (48000 Hz, 0.1 s). `PushFrame(writes)`: applies the frame's APU writes to `ApuSynth`, renders 48000 / 60.0988
  samples (fraction carried: 798 or 799), pushes them (mono to stereo, gain = master volume / 100). Latency cap
  60 ms: a frame that would exceed it is dropped and counted; when the buffer would run dry, 1600 samples of silence
  are pushed first (prefill, counted as refills). DMC reader over the fixed bank (`ClassicRomAddress.Physical(14|15,
  addr)`); a byte missing from the pack reads 0 and is counted. Headless: no Godot audio, the synth still runs.
- `godot/Scripts/Video/PpuFrameSource.cs` (scope extended): owns a `ClassicApu`, passes it to
  `ClassicPresentation.Step`; each queued frame carries the writes made after it was queued (Core: sink, then sound
  driver, so a write belongs to the last queued frame); writes before the step's first frame are carried into the next
  frame; `TryTake(indices, writes)`, `DropQueued(writes)`.
- `godot/Scripts/Loop/MatchRunner.cs`: creates the player (volume from `user://settings.cfg` `audio/master_volume`,
  default 80), applies the fast-forward's writes, pushes one frame per console frame; prints
  `KUNIO SMOKE AUDIO samples=…` after 60 frames and `KUNIO SMOKE AUDIO END …` at the end; status line shows drops.
- `godot/Kunio.Client.csproj`: reference to `src/Game.Audio`.
- New task `tasks/E8-*/e-dmc-samples` (handoff below).

## Verified
- `./scripts/Test-GodotClient.ps1`: `KUNIO SMOKE OK`, exit 0.
- With `-Capture a5-field-a-232e7de4`: `KUNIO SMOKE AUDIO samples=47921 frames=60 writes=7103 peak=0.205
  dmc_missing=811` (pack); ROM mode `peak=0.333 dmc_missing=0`. 47921 = 60 × 48000 / 60.0988 (expected ~47 900).
- Movie Maker recording (ROM mode, 25 s, autoplay): `artifacts/video/prototype-audio.avi` (private) has a 48 kHz
  stereo PCM track, RMS 0.023-0.034 every second. Before the prefill the track had ~44 ms gaps (buffer at zero);
  with it: 3 refills (1600-sample silences at 7.11 s and 17.25 s), 4 dropped frames, 8 generator skips in 25 s;
  the other zero runs (0.2-2.8k samples) are presumably silence in the game (not checked against an emulator).

## Not verified
- Not listened to by me; music and effects must be checked by ear in a real-time run (Movie Maker runs at fixed
  1/60 s steps, real time has jitter). Latency in real time not measured.
- Volume level relative to other games (RMS ~0.03 at volume 80) not tuned.
- Pack mode lacks the DMC sample bytes (811 missing reads in 3 s): drums/samples are silent with the pack.

## Handoff
- E8.e: add the DMC sample ranges to the classic pack (they are read by the APU, not Core, so the read inventory
  misses them).
