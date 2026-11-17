# E1.2.j notes

Audit: for each movement 0..$5F, address = word 06:803F + 2·m, checked against the registered
addresses and the `ClassicAirMovement.Handles` gate. Three numbers were excluded only by the gate:

- `$0E` → 837D (same as `$11`): 9927 + 9B34 on entry, then 810F with A = 3. No movement-dependent code.
- `$3D` → 8835 (same as `$5A`): the only movement-dependent read is `$0459,X` bit 6 (ASL/BPL at
  8820..8824) selecting the launch byte 06:8833+Y; `$3D` has bit 6 clear → Y = 0.
- `$59` → 87FC (same as `$3C`): sets bit 7 of the angle like `$3C`; bit 6 set → Y = 1.

Change: gate and switch cases extended; `Handler3C5A` sets bit 7 for `$3C`/`$59` (address 87FC).
Tests: generic player handler test 68/68 (three new cases, 12,000 states each); match replay green;
headless run advanced from step 1225 to 1539 (now stops on ball movement $0F, E1.3.b).

The remaining unported entries after this audit are exactly those of the E1.2/E1.3 cards.
