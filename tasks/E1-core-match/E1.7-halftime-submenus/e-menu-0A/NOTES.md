# E1.7.e notes

Files: `src/Game.Core/Screens/HalfTime/ClassicMenuScreen0A.cs`, `src/Game.Core/Screens/ClassicTextWriter.cs`
(07:C317 → 00:AE86), `tests/.../Screens/ClassicMenuScreen0ATests.cs`; `ClassicKickoffSetup.Faces` (far $19
= 05:BD38) internal; routing $59 = $0A.

Confirmed (ROM differential):
- Menu $0A, 3000 states: 2899 compared, 731 entries (99 PPU fade reads, 2 D062 exits skipped).
  Entry A295: $052C := 0, BD38, figure 0 = movement 9, three numbers + one letter of 05:A43C + 7·$05D1,
  name via B1FF (word at $C000 + player · 5), texts via AD91 (tile pairs $DA/$DB/$FF), text writer
  armed with text $05D1 + 1. State 1: text writer each step while the fade is done; when it stops,
  D047; after the fade-out $59 := $5B (no D062 wait here).
- Text writer 00:AE86, 20,000 random states: 19,947 compared (3 unmodelled reads, 50 commands ≥ $FA).
  Modes and commands documented in the class. Command $FA jumps to 00:84A9 (sound engine code) and
  $FB+ further; Core refuses them (no text uses them as far as the tables were read — hypothesis).
- 05:AD91 / B1FF / A3D3 rely on ASL carries (documented inline).

Hypothesis: the player profile screen with a typed description.
