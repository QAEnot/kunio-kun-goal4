# E25.k notes

## Files
- `src/Game.Presentation/Modern/FieldNumbers.cs` (new): every human's number over its player in the field view (3 x 5
  digits x2, outlined), bottom at the ROM marker's last line (lifted − $20 − 11 + 8); hidden objects get none.
- `src/Game.Presentation/Modern/SpriteLayer.cs`: `HideSlotMarkers`: the modern parts leave out objects $0E-$12 with
  movement 2-5 (the slot markers); the ball marker (movement 1) and the classic OAM stay.
- `src/Game.Presentation/ClassicPresentation.cs`: both on with `HumanControl` (extended line-ups, netplay).
- `tests/Game.Presentation.Tests/Modern/FieldNumbersTests.cs`: numbers 7 and 12 at the expected place; hidden: none.

## Confirmed (cause)
- Field markers: 07:CBD6 kinds 2-5 follow `$0568+slot` with animation 07:CD23 = $80+slot; `HumanWindow` puts side t's
  captain in slot t and its next human in slot 2+t, so the field showed slot digits, the minimap human numbers.

## Hypotheses
- Without `HumanControl` (4 local pads, PadHumans = pad + 1) the ROM's markers are kept: they already agree there.

## Tests
- FieldNumbersTests|HudTests 15/15; Human|Twelve|Marker|SpriteLayer 10/10; client smoke by finish.
