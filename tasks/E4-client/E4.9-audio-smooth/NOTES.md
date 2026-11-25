# E4.9 notes

## Files
- `src/Game.Audio/AudioPacer.cs` (new): dynamic rate control. Each console frame renders
  `48000 / 60.0988 × (1 + adjust)` samples. `adjust` is at most ±1 % and is proportional to the distance of the
  smoothed fill (EMA 0.02) from the target. `ApuSynth` advances by CPU cycles per sample, so the change makes a frame
  of APU time slightly longer or shorter; the pitch does not change.
- `godot/Scripts/Audio/ApuPlayer.cs`:
  - target fill 50 ms (2400 samples);
  - below 5 ms before a push (start, stalled window) silence up to the target goes first;
  - a frame is dropped only when it does not fit the generator;
  - the old 60 ms latency cap and the "about to run dry → 1600 samples of silence" rule are gone;
  - `--audio-log` prints the fill range, adjust, refills, drops and skips every 60 frames.
- `godot/Scripts/Loop/MatchRunner.cs`:
  - `--audio-log` switch;
  - the input smoke uses the default bindings (it presses the default Right key, and failed on a machine where pad 1
    was rebound to WASD).
- `godot/Kunio.Client.csproj`: the client is built with `Optimize=true`, and the game libraries with
  `Configuration=Release` in every client configuration (see "Confirmed").
- `tests/Game.Audio.Tests/AudioPacerTests.cs` (new): 6 tests.
- `tasks/E4-client/E4.10-pad3-freeze/TASK.md` (new card, see "Found on the way").

## Confirmed
- **Before (real time, window and sound, 20 s, Play + autoplay, pack):** every second about 28 of 60 frames were
  dropped and about 14 silences (33 ms) inserted; the fill swung 0-60 ms; the generator skipped 1-6 times a second.
  These cuts were the choppy sound.
- **Cause 1: Debug build.** The editor's F5 and the smoke build Debug. A logic step with its three PPU frames cost
  ~33 ms there. The Release benchmark of the same path costs 4.2 ms median, p90 4.6 ms (1000 match steps from
  power-on). So every third host frame took 33 ms, the game ran at ~48 fps and the sound came in bursts.
- **Cause 2: the window.** A 17-60 ms window with hard cuts could not absorb even normal bursts.
- **After (same run):**
  - 0 drops, 0 skips and 0 refills after the first second (1 refill and the generator's start-up skips in the first
    second);
  - the fill settles at 50-52 ms (min 33-37, max 61-65) with adjust −0.01…−0.03 %;
  - right after the start the fill is ~96 ms (burst while loading) and converges in ~10 s.
- **Pause:** Play 07:C615 sends sound request 0 then $2D when pausing, and `$55A` (the match music from its start)
  when resuming. Core's sound driver equals the ROM APU write by APU write, including request 0
  (`ClassicSoundDriverTests`: 160 random sequences). With rapid pausing the music restarts on every resume, as on the
  console.

## Hypotheses
- **H3 (likely, not confirmed by ear):** the "sound freeze" when pausing often was the client's drop and silence
  bursts, not the game. If the developer still hears a stuck sound after this fix, record Mesen APU writes for the
  same Start sequence (step 3 of the card, not done).
- The ±1 % range is assumed to be inaudible as tempo (a frame becomes ≤ 0.17 ms longer); not checked by ear.

## Tests
- `AudioPacerTests`: 6 passed. Each runs 10 simulated minutes, with 10 ms device chunks, a device clock off by
  ±0.1-0.2 % and host frames ±2 ms at 60 Hz, 144 Hz and a slow 20 Hz host. Results: 0 underruns, 0 overflows, the
  smoothed fill within ±30 % of the target.
- Full Release solution:
  | Project | Passed | Skipped |
  |---|---|---|
  | Core | 496 | 5 |
  | Presentation | 135 | 5 |
  | Oracle | 82 | 1 |
  | Content | 39 | 0 |
  | Audio | 50 | 0 |
- Client smoke: default, `-Play -Skip 3000 -Autoplay` and `-Capture a5-field-a` all pass (`dropped=0 refills=0
  underruns=0`).

## Found on the way
- **E4.10.** 07:CEA0 (the pad 3 Select freeze) loops forever in Core because every host returns the same pads within
  a step. Found with random 4-pad input in a benchmark: the step hung on the title screen. The ROM oracle never fed
  pad 3. It hangs the client (third joypad + Select) and would hang a server. Card E4.10, to do before E5.f.

## Handoff
- The developer listens: choppiness and pause spam (F5, Play).
- E5.n (audio under rollback) can reuse `AudioPacer`: after a rollback the frames come in bursts too.
