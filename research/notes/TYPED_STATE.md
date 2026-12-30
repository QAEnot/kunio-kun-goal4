# Typed state for a running match

## Boundary

Use a borrowed view of the existing 2,048-byte CPU image. `ClassicMatch` continues to own it.
The optional controller, pause, rules and replay fields in a snapshot follow the image and
remain the responsibility of [ClassicMatch](../../src/Game.Core/ClassicMatch.cs).
Construct a view only over the exact image. The size check is currently in
[ClassicPadInput.cs](../../src/Game.Core/ClassicPadInput.cs) as `ClassicRam`.
The adapter must never change the snapshot length, byte order or the bytes covered by the hash.

A copied object graph would require write-back before each original routine, interrupt, rollback
and comparison. Mixed code could observe stale fields. A `readonly ref struct` over a span
cannot escape into a field of an ordinary class. Loads become visible immediately through the
same view. Acquire a new view after replacing the backing buffer. No field cache or write-back.

## Map and evidence

[RAM_MAP](RAM_MAP.md) lists observations from traces. The coordinate and velocity bases come
from [SOURCE_MECHANICS, Object fields](SOURCE_MECHANICS.md#object-fields) and the existing
integrator. In the following table add the object index to **each** base in the row.
Objects 0 through 11 are players, 12 is the ball. Weather and markers are outside this API.

| Proposed member | Bases in the image | Interpretation |
| --- | --- | --- |
| Object.X | $0314, $0327 | Unsigned whole word. Fraction at $0301 stays independent. |
| Object.Y | $034D, $0360 | Ground depth. Fraction at $033A. |
| Object.Z | $0386, $0399 | Height bits. Fraction at $0373. Callers retain signed comparisons. |
| Object.VelocityX | $03E8, $03F6 | Low then high, 14-byte spacing. |
| Object.VelocityY | $0404, $0412 | Same encoding. |
| Object.VelocityZ, Gravity | $0420, $042E and $043C, $044A | Later motion leaf. Keep carry and sign extension in existing routines. |
| Object.Active | $0074 | Low seven bits differ from $7F. See FieldMotion and FieldNumbers. |
| Object.Movement, Facing | $0459, $04A3 | Keep flags in the raw bytes. See ClassicBallCarry. |

| Subsystem | Addresses | Verified interpretation and next boundary |
| --- | --- | --- |
| Ball | $0492 bit 6, $04D6 | Possession and last owner are distinct. ClassicPadRouter.SelectContext and ClassicBallContact set the precedent. A presentation carrier must also be a valid player. |
| Match | $0058, $0059, $005C, $05E6 | Screen, sub-screen, flags and console frames per step in ClassicMatchStep. Leave pause extensions outside RAM. |
| Controllers | $0568 + pad | Resident object in the four-pad window. HumanControl owns extended assignments. See HumanMarkers.Fill. |
| Teams | $052E, $052F | Score bytes used by ClassicNetMatch.Winner. Team identity follows match configuration. |
| Clock | $05BE through $05C1 | Ordered countdown in ClassicMatchClock. Preserve borrow and stoppage branches before exposing higher-level time. |
| Camera | $00EC through $00EF, $00F0 through $00F3 | Scroll and sprite projection copy have different lifetimes in FieldMotion. |
| AI | $001C and other scratch locations | Meanings change by routine in ClassicAiTeam. Keep them local. |

## API and migration

```csharp
var field = new ClassicFieldState(ram);
int delta = (field.Ball.X - field.Player(index).X) & 0xFFFF;
var edit = new ClassicFieldEditor(drawingSample);
edit.SetGroundPosition(index, x, y);
```

1. **[E9.b](../../tasks/E9-typed-state/b-field/NOTES.md)** implements
   [ClassicFieldState and ClassicFieldEditor](../../src/Game.Core/ClassicFieldState.cs) for the E26
   drawing samples and the ball-contact facing and wet velocity routines. `Player` checks slots
   0–11. `Object` includes the ball for routines that accept every slot through 12.
   The editor writes whole ground coordinates and planar velocity. The fractions stay intact.
   `PauseFlag` describes bit 7 of $005C only. A complete pause decision still uses ClassicStepState.
2. **[E9.c](../../tasks/E9-typed-state/c-ball-clock/NOTES.md)** adds single-axis writes and
   vertical velocity to the carry and shot code. The last owner's raw byte still indexes the
   ported routines during transitions. Consumers that want possession use `Carrier`.
   [ClassicScoreboard](../../src/Game.Core/ClassicScoreboard.cs) exposes both sets of digits,
   half and BCD scores. Time comparisons use whole digits. LOSS also reads the fraction.
   The scoreboard uses field sides. The network adapter maps hosts to logical team order.
3. **[E9.d](../../tasks/E9-typed-state/d-bot-inputs/NOTES.md)** reads the visible field
   and scoreboard through these views for each AI strategy. The live host supplies the buttons.
4. **[E9.e](../../tasks/E9-typed-state/e-teams/NOTES.md)** uses ClassicTeamState and
   ClassicTeamEditor for the two engine sides. The engine id and stock flag are independent.
   Positions use the interleaved roster. Japan 2 keeps its six-character offset and the
   career squad resolves its own twelve-player order. Pads and logical teams stay separate.
5. **[E9.f](../../tasks/E9-typed-state/f-controller-window/NOTES.md)** uses ClassicPadWindow for
   the assignments, buttons and seven gesture columns of the four resident slots. HumanControl
   retains all twelve assignments, records and press counters. Open play updates the CPU bit
   from every human. Only shootouts infer control from the four assignments alone.
6. **[E9.g](../../tasks/E9-typed-state/g-restarts/NOTES.md)** shares these fields with the set-piece
   handoff, restart calls and replays. The scorer uses the last owner even after release. Visibility
   subtracts signed height from the projected ground position. The keeper restore operation
   ORs the whole saved byte after clearing the temporary CPU bit.
7. **[E9.h](../../tasks/E9-typed-state/h-passes-skills/NOTES.md)** moves passes and skills to
   the same views. The first matching slot supplies the hold and pending A/B input. A captured
   owner offset can survive a new contact. Pass lead changes only the high velocity bytes,
   curl writes low then high, and a held shot installs its velocity pairs high byte first.
   Juggle reach tests the downward sign and both height bytes. The shot timer uses the low byte.
8. **[E9.j](../../tasks/E9-typed-state/j-pad-routing/NOTES.md)** moves open play and kickoff
   input to the same fields. The router tests the assignment sign before reading control flags.
   Positive offsets can address adjacent columns. At kickoff a button queues the action by pad
   index while the direction and the CPU fallback use the raw owner offset.
9. **[E9.k](../../tasks/E9-typed-state/k-score-gestures/NOTES.md)** routes score-screen
   input, polling and gestures through the same live slots. Both routers copy the five
   post-gesture bytes into $1D–$21. Only open play rejects a negative assignment. At $FF
   the score action aliases the first pending button timer, and at $EA the state flags
   alias the first action edge. Read the flags after the gesture update.
10. **[E9.l](../../tasks/E9-typed-state/l-skill-pause/NOTES.md)** covers the remaining
    direct pad reads in PauseFlow and CustomSkillState. The pause bit is one flag in $5C.
    Custom moves require the entire byte to be zero. The requested angle at $04B0 and the
    movement angle at $0496 have different lifetimes.
11. **[E9.m](../../tasks/E9-typed-state/m-kickoff-setup/NOTES.md)** uses the live views
    for kickoff, both shootout paths and a single penalty. Setup writes the first assignment
    before checking the count. Formation reads can alias earlier stores in the same row.
    Preserve the high-first velocity and gravity resets, the low-first height and position
    writes and the order of reads from a sparse pack. The two shootout modes compare raw
    scores after different numbers of kicks. Read the shootout flag again after deciding a pair.

12. **[E9.n](../../tasks/E9-typed-state/n-match-state/NOTES.md)** covers the remaining
    match routines, score and victory screens, menus, video, audio, server and Godot client.
    The public ClassicMatchState accepts a CPU image or a snapshot and reads its CPU prefix.
    ClassicMatchEditor exposes individual edits. Keep the existing field and team views for
    checked gameplay indices and use ClassicScoreboard for BCD and clock semantics.
13. **[E9.o](../../tasks/E9-typed-state/o-statistics-audits/NOTES.md)** moves the referee and
    self-play observers to these views. Use Carrier for current possession and LastOwner for
    the previous touch. Keep the raw formation mask, the low height byte in decisions and
    signed 16-bit height in the exported frame. The first four pad assignments and the
    extended human controller map are separate sources.

## Internal adapter contract

The internal ClassicImage and ClassicImageReader views borrow writable and read-only spans.
ClassicLayout defines the shared columns. ClassicWord binds a pair of bytes in the original
image. Its Write stores low then high. If the ROM writes in reverse, or a read can fail
between stores, use Low and High explicitly. Signed arithmetic and wrapping stay at the
point where a routine chooses them. No view or derived coordinate is stored in a snapshot.

- Slot and Team index the original columns. They take offsets because the CPU may select
  weather, markers, off-roster bytes or a sentinel. For example, 02:B53D resets nineteen
  objects, so the end of one velocity column overlaps the next. The setup in 02:B429 has
  a different list of stores. Both use the same live image as the rest of the match.
- Scroll and projection are separate until 07:CAEE. Updating one pair must not eagerly
  publish the other. The graphics port and the menu writer share ClassicVramBuffer.
  The four blocks at 01:B44C span sixteen bytes over the AI target columns.
- Scratch is the zero-page window. Numeric indices here are CPU work locations, reused
  for different purposes. Absolute indexed addressing can cross this window. In particular
  03:9ABC and 07:F9DE index the AI list from $2C through page one. The audio adapter
  applies the $07FF mask to the final address after adding the channel index.
- Read-only observation of a short prefix checks only the requested field. Public match,
  field and team entry points that require a complete image keep their size checks.
  Image copies at the snapshot, replay, graphics and ROM-comparison boundaries remain explicit.

Run `python scripts/check_typed_state.py` to detect common direct image accesses outside the
adapters. The check is lexical. It complements independent byte-level differential tests,
which must continue to construct and inspect raw images without using the new field map.

Acceptance budget for the first leaf is zero heap allocation per access after warm-up, no new
per-match or per-snapshot storage and zero additional full-image copies. Compare the same
deterministic replay, Mesen traces, contact tests, presentation and network hash tests across
migration. Timing is diagnostic and separate from the byte-equality requirement.
