# E1.2.g notes

Files: `src/Game.Core/Movements/Player/Movement896C.cs`, `tests/.../Movements/Player/Cases896C.cs`.

Confirmed (listing + ROM differential, 12,000 states for each of $49/$4B/$4D/$4F):
896C has no movement-dependent code. Fresh: 9927, sound $3C, $0420/$042E := 0,
$04BD := (($05FD + 2) << 2) & $FF. Every step: JSR 8B6C (`EndMovement`, returns normally) when
$04BD = 0, then A133 and 8A1F.

Hypothesis: a hovering/stunned state whose duration grows with $05FD (the card guessed wind strength;
not verified).

Tests: generic player handler test 75/75; match replay green; headless run advanced to step 3155
(player movement $27, E1.2.d).
