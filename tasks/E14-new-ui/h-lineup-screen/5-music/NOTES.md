# E14.h.5 notes

## T358's sound driver (confirmed: ROM compare and `T358Machine` runs)
- APU writes on the music screen come from code run with PRG banks $10/$11 at $8000-$BFFF (log: `KUNIO_T358_APU=1`, `apu.txt`).
- Banks $10/$11 are the original's bank 00 (16 KiB): the driver code differs only in its RAM (every `$07xx` state address is
  `$60xx`, the silence loop's end $07E6 -> $605F) and the sound table load (00:808B `LDA $89FD,X` -> `LDA $BDAF,X`). The note period
  table (897B), the command table (836E/838E) and sound data $8A00-$A9FF are byte-equal.
- The table at $BDAF: the original's 80 entries, then $51 AB51, $52 AEFD, $53 B1D9, $54 B5AB, $55 B9A1 (new data at $AB51-$BDAE, over
  the original's tune $0E), $56 7C4F. $7C4F lies in the $6000 RAM, which the boot fills from bank $3D (run: equal there): it is the
  original's tune $0E (the tournament ending), moved. T358's own $0E pointer (AB4F) now points into $51's data.
- No new DMC sample: the only `$4012` write in the runs is the title's ($FB).

## The list (02/8B, confirmed: text from the tile dump, table at $FFE0 of the fixed bank)
`02 | 51 52 53 54 55 | 04 06 03 05 0D 01 07 56`: Рандом, Ромхак1-5; Карнавал Nekketsu, Гимн Кубка Technos, УнбаБиБонба, БКБК Самба NO3,
Да!Да!Вперёд!, Nekketsu FC, Тайфун, Финал Кубка Technos (the Latin letters k, h, n, s, t, u are tiles $4D40-$4DE0, outside our font
map; read from the words). The right column is the original's 02/0B list (05:A6C9 `04 06 03 05 0D 01 07`), whose last entry (by
region, 05:A6D1) T358 replaced by $56.
- Run: the cursor's move requests its tune at once ($51, $52 on Down), A requests $33 and returns to 02/84; the choice is `$055A`
  (02 -> 52), the original's match tune byte (the kickoff requests it). One byte for the match.

## Our driver plays T358's tunes (test)
`T358MusicTests.TheOriginalsDriverPlaysTheHacksTuneAsTheHackDoes`: `ClassicSoundDriver` with the sound image, tune $51 from silence,
against the hack's writes to $4000-$400F after its request: every frame from the fifth on equal (the first ones differ by what played
before: the locker room's tune there).

## Implementation
- Pack: `audio/t358-music.bin` (kind `sound-image`, CONTENT_PACKS §3.12): table address + $6000-$BFFF.
- Core: `ClassicSoundImage`; the driver reads it when passed or set on the match (`ClassicStepState.Sound`, `ClassicMatch.Sound`); a
  match's sound request accepts $51-$56 only with an image.
- Client: `MusicScreen` (T358's layout, cursor plays the row, A/Start takes it, B leaves), `MusicPreview` (the driver on its own RAM
  into an `ApuPlayer`), `LockerRoomView.Music` -> `$055A` of the start state or, at half time, of the held match. Рандом: one of the
  available tunes at random when chosen. Without the image the T358 rows are dimmed.

## Hypotheses
- Both captains choose; the later choice wins (one byte, as in T358's run; T358's behaviour with two choices not run).
- T358's Рандом (row value $02, the locker room tune) is resolved by code not read; ours picks at once.
