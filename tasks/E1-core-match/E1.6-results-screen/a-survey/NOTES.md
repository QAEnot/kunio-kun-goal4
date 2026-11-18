# E1.6.a survey notes

Screen 3 = 07:C26C → far $2F = 02:BB5D, `LDA $59 / JSR C053` with 11 sub-screens:
0 BB78 setup (palettes BA66, figures BB3C, fade-in, sound $0B), 1 BBB1 waits for the music, 2 BBCE text
screen $1C (team texts 02:BCD0) until A/B/Start or the timer $0589/$058A (AE7C), 3 BD00, 4 BDC0,
5 BE42, 6 BE59, 7 BE76 (text writer C317), 8 AA95 / 9 AAD9 (screen 0 with the scrolling ending,
02:AE01 timeline), 10 BE95. ≈ 580 instructions not shared with the ported far $2D/$2E (victory figures).

Dependencies Core does not have yet:
1. **Sound driver state.** Sub-screen 1 (BBBA) waits until `$07E5` bit 1 is clear — a flag of the bank-00
   sound driver that runs in the NMI. A ROM-wide search finds no other game-logic read of the driver's RAM
   ($07xx) outside bank 00 except this one (and the request queue in 07:C2E4, already ported).
2. NMI-paced waits: AE3D (eight frames, `$51` polling), D062 fade loops (C04A), D047/D04F fades — these
   fit the existing convention (one fade step per frame / immediate VRAM flush).

Options (decision needed, see E1.6.b):
- A. Port the sound driver's state machine into Core (deterministic; the presentation would only render
  the APU registers it produces). Also unblocks faithful audio for E4.6. Largest effort.
- B. Let the host report "music finished" as an input (like the pads). Cheap, but the result screen's
  timing would then depend on the presentation — not acceptable for a server-authoritative simulation.
- C. End the headless match at $58 = 3 (results) and leave screens 3+ to a later epic.
