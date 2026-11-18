# E1.8.a notes

Files: `src/Game.Core/Sound/ClassicSoundDriver.cs` (`ClassicSoundDriver.Request` = 00:8006,
`ClassicSoundDriver.Update` = 00:8183, `ClassicApu` = APU register output + write log),
`src/Game.Core/ClassicSoundEffects.cs` (07:C2E4 now calls the literal 8006; the old partial initializer
and its "IDs $51..$7F / $FB..$FF not ported" restriction are gone), `tests/.../Sound/ClassicSoundDriverTests.cs`.

Confirmed (ROM differential): 160 sequences from silence with random requests ($01..$50 and the
commands $00/$FB..$FF) and 60..600 frame updates each — 52,432 calls, all RAM equal and the same
93,057 APU writes in the same order. Core suite 395/397 (2 opt-in skips) after routing C2E4 through it.

Driver structure (bank 00):
- 8006: X = $07E6: 0 silence (8166), $01..$7F start sound (00:89FD table, 80B0 with priority $80),
  $FF resume ($0701, else end channels 7..4), $FE pause ($0701 := $0700, $4015 := 0), $FD pause + $07E5 bit 6,
  $FC silence keeping $0701, $FB clear $07E5 bit 5, $80..$FA silence. $07E5 bit 7 = driver ready.
- 80B0: header (priority $02 vs $0703+channel, optional delayed follow-up $0702/$0703 with $07E5 bit 5),
  one 3-byte record per channel (channel, stream pointer).
- 8183: delayed request; effect channels 8..4 (81F0 + 8614); unless paused: music 2..0 vibrato (88D9),
  output (8614), pulse envelopes (86A3); tempo $0705 accumulated in $0706, on overflow channel 3 (81F0) and
  2..0 (81FC, with release countdown $0796).
- Stream bytes: < $40 length/time, $40..$BF notes (829E; channel 3 → drum sounds via $07BF table and 80B0),
  $C0..$DF commands 00:836E/838E (pitch, fine tune, volume, loops $0754/$075D, call/return $0766/$076F,
  end 8559, nested request 84B5, DMC $0741/$0753/$074A, vibrato $07B3/$07B6/$07BC, repeat $0778).
- 8614: per-channel register refresh flags $070C (bit 7 restart, 6 duty, 5 period from 00:897B/89BC,
  3 volume, 2 sweep, 4 release); channel 8 = DMC. 88BB writes the shadow $07C1+4·ch+r and the APU through
  the RAM trampoline $07E1 (`8D xx 40 60` = STA $40xx / RTS), skipped for a music channel while its effect
  channel ($0719,ch) plays.
- $07E5 bits: 7 ready, 6 paused, 5 delayed request pending, 1 music playing (cleared by 8559 when channels
  0..3 are all off) — bit 1 is what the results screen waits for.
