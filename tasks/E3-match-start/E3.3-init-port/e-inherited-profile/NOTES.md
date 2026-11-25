# E3.3.e ? inherited-state evidence and unresolved native startup

## Delivered

Read-only origin and focused counter probes, a pinned PowerShell runner and
verify_inheritance.py. Private outputs remain ignored. The runner validates
ROM SHA-256, exact Mesen version and AllZeros settings, preserves prior files,
uses scripted input only, and checks successful first-kickoff termination.
No emulator/ROM/RAM writes, savestates or copyrighted tables are committed.

## Confirmed

The normal A+Start 8-of-120-frame path reaches 07:C478 screen0/sub0 at frame851.
The initial reset RAM really is all zero. All 2,048 last-write origins agree
with the independently captured endpoint; 123 bytes have no write and retain
power-on values. Reset 07:FDED..FE0B derives raw seed $2525; exactly 616 EE35
calls reproduce the complete final RNG state. This is evidence for this input
path, not a user-seed mapping for arbitrary teams/modes/weather.

607 completed menu main-loop steps do NOT give $0300 by simple modulo counting.
A separate complete write history explains every write, including 6502 RMW
old/new pairs. Title routine 02:AE49 clears $0300 through STA ($2C),Y at AE5A
(callback PC AE5C) at frames16/214/277; 02:AC4B clears it again at frame277.
Runtime clearing 07:ED39 also writes it initially. Main-loop INC at C486 is the
other source. Replaying these events exactly produces the target counter.

Pad held/new bytes have their last poll at frame840; $5A preserves menu sub84.
Figure movements originate at 05:91BB and music at 05:8864. These are native
menu writes, not interrupt defaults. A writer PC is observed callback state and
may point after the instruction; ROM anchors/disassembly establish semantics.

## Validation and limitations

The shared verifier reconstructed 3,802 ordered writes over 17 full-RAM
boundaries, 337 distinct bytes, and matched the independent default-d and fresh
e3-completion-a reference. Origin run e3-inheritance-b and counter run
e3-counter-a have identical full endpoints and pass seed/write-history checks.
The first origin run e3-inheritance-a hit the 120s timeout; it is retained and
is not accepted. The reproducible runner allows 600s for full origin tracking.
Release native transition/display: 24,000 calls passed, zero rejected. Full
solution before API addition: Core401 passed/3 skipped, Oracle82/1, Content23,
Presentation33; Net has no tests. Focused current startup/API: 17/17 passed.

## Blocker / required continuation

The native factory still lacks the boot/title/pre-confirmation menu schedule.
ClassicMatchStep sends screen1 to C25D externally; ClassicHalfTimeMenu.Handles
covers menus4/7/8/9/A/B/D/F, not startup menus0..3. No complete per-byte inherited
profile or justified interrupt mask has been derived for arbitrary options.
Two identical cold boots and a list of last writers cannot replace those ports.

Per the task-system split rule, E3.3.e is blocked on scoped child .1 (inventory
and split missing native paths) and .2 (profile acceptance after those ports).
E3.3.f explicitly depends on these children as well as this unresolved parent.
E3.4 still needs menu-only default/other-team/rain/two-human references compared
to a real factory. E3.5 must not produce a fabricated play/replay result while
NewMatch remains guarded. E3 is not complete.


Final reproduction through the committed runner: e3-inheritance-verified and
e3-counter-verified both reached frame851, passed 36 startup + 3 provenance
ROM anchors, all 2,048 origin values, all counter events and exact RNG counts.
Their full endpoints match. Manifests pin emulator/ROM/settings and unchanged
AllZeros configuration. Private files are in this worktree's ignored
research/traces/start-survey/; the initial exploratory runs remain in the main
checkout. Both probes completed successfully with the longer timeout.

Reproduce:

```powershell
./tasks/E3-match-start/E3.3-init-port/e-inherited-profile/Invoke-InheritanceProbe.ps1 -Stem fresh-origins -Kind inheritance
./tasks/E3-match-start/E3.3-init-port/e-inherited-profile/Invoke-InheritanceProbe.ps1 -Stem fresh-counter -Kind counter
python tasks/E3-match-start/E3.3-init-port/e-inherited-profile/verify_inheritance.py --stem fresh-origins --counter-stem fresh-counter
```

## Resolution (2026-11-25)
- E3.3.e.1 and all its leaves (a..p) ported the native path from power-on through the title (incl. the attract demo)
  and the start menus; E3.3.e.1.o runs it in the main loop equal to the ROM step by step (default route: 638 steps,
  851 frames — the probe's frame).
- E3.4 captured four menu routes in Mesen; E3.3.e.2 classified every boundary byte (power-on RAM: 35 untouched
  zero-page bytes; RNG; presentation-only; ROM-derived). See b-profile-acceptance/NOTES.md.
- The production builder (E3.3.f) can derive the boundary from inputs: power-on RAM, RNG state after power-on, menu
  route.
