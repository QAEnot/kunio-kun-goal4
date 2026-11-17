# E1.2.a notes

Files: `src/Game.Core/Movements/Player/Movement80F9.cs`, cases `Cases80F9.cs` (7 movement numbers),
`Cases812E.cs`, `Cases817F.cs`; `Movement879F.CopyVelocity` (06:8C72) made internal.

Confirmed (listing + ROM differential, 12,000 states each):
- 80F9 = RTS for $00/$13/$17/$18/$1E/$1F/$2C (no-op handler).
- 812E ($14): 9927 when fresh; every step 8C72 from Y = $04CA,X; `$5C` bit 6 → $0459 := $30; else by the
  linked object's movement & $7F: 01/21/1D/20/0F/11 → A5A7 + 9D29; 07/22/43 → $0459 := $47; else $30.
  ($47 is written without the started bit, so the next step starts 8B37 fresh.)
- 817F ($1A): fresh → 9927, 9B34, $04A3 := 06:81A5[$0327 != 0], $03AD &= $7F; every step 810F with A = 3.

Hypotheses: $14 = riding along with a linked teammate (stacked-player moves) until the partner leaves
its ground movement; $1A = a reset to a fixed facing per side (kickoff positioning).

Tests: generic player handler test 90/90; match replay green.
