# ROM analysis

Analyzed: 2026-11-07. All offsets are zero-based file offsets; section ends
are exclusive. This report contains metadata, not an extracted ROM/asset dump.

## Input and confirmed header

Local input: `research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes`.
The filename identifies the supplied input, but does not independently prove
region, commercial revision or dump provenance.

| Property | Observed value |
| --- | --- |
| File size | 262160 bytes (`0x40010`) |
| SHA-256 (entire file) | `39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661` |
| Header bytes | `4E 45 53 1A 08 10 40 08 00 00 00 00 00 00 00 03` |
| Header format | NES 2.0: `(header[7] & 0x0C) == 0x08` |
| Mapper | 4: `(header[6] >> 4) OR (header[7] & 0xF0) OR ((header[8] & 0x0F) << 8)` |
| Submapper | 0: `header[8] >> 4` |
| PRG ROM | `8 * 16384 = 131072` bytes (128 KiB) |
| CHR ROM | `16 * 8192 = 131072` bytes (128 KiB) |
| Trainer | absent: header byte 6 bit 2 clear |
| Battery flag | clear |
| Header mirroring flag | horizontal (MMC3 can change mirroring at runtime) |
| Trailing bytes | 0 |

NES 2.0 extended size nibbles (byte 9) are zero, so both ROM sizes use
linear encoding. Header bytes 10 and 11 declare no PRG/CHR RAM or NVRAM;
these are declarations, not proof of physical board memory. Header byte 12
declares NTSC timing. Byte 15 declares expansion device code 3; no runtime
peripheral behavior has been investigated. No header repair was performed.

## File layout

| Region | Start | End (exclusive) | Size |
| --- | --- | --- | --- |
| Header | `0x00000` | `0x00010` | 16 |
| PRG ROM | `0x00010` | `0x20010` | 131072 |
| CHR ROM | `0x20010` | `0x40010` | 131072 |

The sum exactly matches the actual file size. In particular, interrupt
vectors are at the end of PRG, not at the end of the file.

## MMC3 PRG interpretation

Mapper 4 metadata selects the MMC3 family. Standard MMC3 mapping divides this
PRG into 16 physical 8 KiB banks, indexed 0..15. Bank `b` begins at
`0x10 + b * 0x2000`. The tool supports power-of-two standard MMC3 PRG
configurations and rejects unsupported mapper/submapper/size combinations.

| CPU window | PRG mode 0 | PRG mode 1 |
| --- | --- | --- |
| `$8000–$9FFF` | R6 | bank 14 |
| `$A000–$BFFF` | R7 | R7 |
| `$C000–$DFFF` | bank 14 | R6 |
| `$E000–$FFFF` | bank 15 | bank 15 |

The PRG mode is bank-select register bit 6. Standard MMC3 uses the low six
bits of R6/R7; for this 16-bank image only the low four bank bits reach ROM.
The inspection tool takes explicit state, rather than assuming initial R6/R7
values. This is a mapping model, not evidence of actual game register writes
or a verified physical MMC3 silicon revision.

## Confirmed vectors and entry jumps

Bank 15 starts at `0x1E010` and is fixed at CPU `$E000–$FFFF` in both modes.
Vector words are little endian.

| Vector | CPU word address | File word offset | Word value / entry | Entry file offset | Entry instruction target |
| --- | --- | --- | --- | --- | --- |
| NMI | `$FFFA` | `0x2000A` | `$FFF1` | `0x20001` | absolute JMP `$FBBB` |
| RESET | `$FFFC` | `0x2000C` | `$FFF4` | `0x20004` | absolute JMP `$FD8F` |
| IRQ/BRK | `$FFFE` | `0x2000E` | `$FFF7` | `0x20007` | absolute JMP `$FCD9` |

Each entry's opcode is `0x4C` (6502 absolute JMP); the following two bytes
encode the target above. Destination file offsets are respectively
`0x1FBCB`, `0x1FD9F`, `0x1FCE9`, also in fixed bank 15. This confirms the
entry routing only. Handler semantics, IRQ timing and initialization effects
have not been traced.

## Reproduction and limits

Run the commands in [README.md](../README.md). Header and bank tools open the
file read only. The optional local-ROM regression test checks the identity,
sizes and vectors; synthetic tests do not require copyrighted input.

The format and mapping interpretation follows [NESdev NES 2.0](https://www.nesdev.org/wiki/NES_2.0),
[iNES](https://www.nesdev.org/wiki/INES), and
[MMC3](https://www.nesdev.org/wiki/MMC3). These are specification references;
all image-specific numbers above come from the local input. The tools do not
emulate execution or establish a RAM map. No player/ball addresses, movement
formulas, controller state, or in-match bank state are claimed.

Next: trace RESET in Mesen, record mapper writes and RAM initialization with
ROM hash and emulator version, then trace NMI and IRQ before naming RAM fields.
