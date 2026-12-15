# E25.n notes: display pacing

- The E25.l stand counted the host frames before the first step (the wait for T0, about 2.6 s) as repeats: the "155 repeats"
  were that. Now counted from the first drawn step: on an even 60 Hz host 1-2 repeats per 100 s at RTT 40 (2 or 12 humans), 3-17 at
  RTT 117 with loss. The E25.l NOTES baseline's repeat column is wrong by that; the rest stands.
- `NetMatchRunner`: a queue over 6 frames dropped whole (7-14 frames at once after a hold) → `PpuFrameSource.DropOldest(3, writes)`
  drops only the oldest down to 3 (their APU writes applied, the frame being built keeps its writes). Stand, RTT 117 lossy: dropped
  14 → 8 frames, repeats 15-17 → 9-11 per 100 s.
- No separate pacer: on an even host the queue never starves. Unmeasured: a real Godot host's frame jitter (vsync, GC pauses) and
  refresh rates other than 60 Hz; if the developer still sees jerks at low ping after E25.m, log `_droppedFrames` and the repeats
  from the status line (net.status already shows dropped frames).
