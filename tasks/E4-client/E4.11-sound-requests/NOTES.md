# E4.11 notes

## Confirmed: the "hanging" sound
The cause is in Core, not in the output.
- **Request writes were dropped.** `ClassicSoundEffects.Request` (07:C2E4 → 00:8006) called the driver without an
  APU, so the APU writes of every sound request from the main code were lost. Request 0 (`Silence` 8166 + `Done`
  809E) writes `$4015 := 0` and then `$0F`. Clearing `$4015` zeroes the length counters and stops every channel.
- **Effect.** On pause (07:C615: requests 0 and $2D) and on screen loads (07:E828: request 0) the driver state was
  cleared, but the APU kept playing its last notes. Offline render of a match with Start presses, before the fix:
  the level stays at RMS ~0.04 (one tone) through every pause.
- **Also missing:**
  - the power-on writes 07:FDC2..FDCB (`$4017 := $40`, `$4015 := $0F`). From power-on the tone channels were only
    enabled when the driver itself wrote `$0F`; offline, a whole match rendered silent;
  - 07:ECA9 writes `$4015 := $0F` (ECBA..ECBC) before every screen wait. This stops a playing DMC sample.
- **Ported:**
  - `ClassicNmi.Apu` (the step's APU) is passed to the request;
  - `ClassicPowerOn.Run(ram, rom, sink, apu)` stores the two power-on writes;
  - `ClassicScreenLoad.WaitForNmi`, `ClassicMatchStep.Shadow(ECA9)` and the inlined C011→ECA9 of half-time screens
    0A, 0D, 0F, 7, 8 and 9 (05:8953/8947 start with C011) store `$4015 := $0F`;
  - `ClassicPresentation.PowerOn(…, apu)` and `PpuFrameSource` route the writes to the client. A capture start
    begins with the two power-on writes; this is an assumption, see the comment there.

## Confirmed: responsiveness
- Nothing in E4.9 changed input or video. The audio delay grew:
  - E4.9 target 50 ms plus the device latency;
  - 100-125 ms for 10-15 s after the start (a burst while loading).
- **Now:**
  - target 40 ms;
  - `AudioPacer.FastDrain`: up to −5 % per frame above 1.5 × the target;
  - start-up excess gone in ~2 s.
- **Real time, 45 s from power-on (title, demo, menus):**
  - fill 25-53 ms around 40 after 2 s;
  - 0 drops;
  - 1 refill at a heavy screen load.
- **Pause spam (Start every 13 steps, 20 s):** 0 drops, 0 refills after the first second.

## Confirmed: screen changes
- A screen load is one logic step with 10-30 NMI frames. The client renders them at once: one host frame of
  23-34 ms (`KUNIO HITCH` lines with `--audio-log`).
- The frames are still shown one per console frame. The audio buffer absorbs it, with at most one refill in 45 s.

## Tests
- `ApuWritesOracleTests` (new): every step's main-code APU writes equal the ROM's in order, from power-on through
  the menu route into the match, with Start presses in play.
  - default: 1141 steps, 24 Start presses, 159 writes;
  - two-humans: 669 steps, 10 presses, 127 writes.

  Before the fix it failed at step 0 (`ROM [4015=00 4015=0F 4015=0F] Core []`). The NMI driver is excluded; it is
  covered by `ClassicSoundDriverTests`.
- `SubroutineRunner.LastWriteInNmi`: marks the writes made inside an NMI, by stack level, so the 07:FBCB exit
  counts too.
- `AudioPacerTests`: 7 tests.
  - new: `DrainsAStartupExcessQuickly`;
  - the slow-host case is now 30 fps. At 20 fps a 40 ms target underruns about once in 10 min.
- Full Release solution:
  | Project | Passed | Skipped |
  |---|---|---|
  | Core | 498 | 5 |
  | Presentation | 135 | 5 |
  | Oracle | 82 | 1 |
  | Content | 39 | 0 |
  | Audio | 51 | 0 |
- Client smoke (default, Play + autoplay, capture): passed, `dropped=0 refills=0 underruns=0`.

## Not verified
- Not heard by me; the developer listens.
- The half-time screens' ECA9 writes are ported literally but not reached by the oracle routes.

## Found on the way
- **E4.12.** Start during the attract demo leads, on screen 01/0A, to a terrain read of a PPU register. The ROM does
  it too, and Core stops ("Core stopped"). Card E4.12.

## Handoff
- Screen-load hitch: render frames lazily (on take) or step on a worker thread, if it shows. Not needed for sound
  any more.
