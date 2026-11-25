using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen 3 of far $12 (05:8DBC via 8097) — E3.3.e.1.j: the screen after the team choice. A fresh
    /// entry (<c>$59</c> = 3) runs 80DF and the setup 8DD0 (both teams' palettes and figures from <c>$052C</c>/<c>$052D</c>,
    /// two 7×9 name blocks and a 24×2 block for <c>$0529</c> copied from CHR text by 05:BE34, sound 8). States
    /// <c>$05C9</c> (05:8DCC): 0 (8DFD) fade-in; 1 (8E08) wait — Start, or <c>$05D2</c> counted down every 16 frames
    /// (from $38), fades out; once the fade-out is done <c>$59</c> := 4. Objects $0C, 0, 1, 3 run the 8EFF movements
    /// (object 1 walks by 05:8F6D speeds and 05:8FE2 animation scripts, object 3 follows it).
    /// Meaning (the match-up / "versus" screen) is a hypothesis.
    /// </summary>
    public static class ClassicMenuScreen3
    {
        private const int State = 0x5C9, Movement = 0x459;
        private static readonly int[] Objects = { 0x0C, 0x00, 0x01, 0x03 };      // 05:8EFB

        /// <summary>05:8DBC, entered from far $12 (8055 → 8097) after its dispatch.</summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (ram[0x59] < 0x80)                                               // 8DBC..8DBE
            {
                ClassicHalfTimeMenu.Enter(ram, rom);                            // 8DC0 JSR 80DF
                Setup(ram, rom);                                                // 8DC3 JSR 8DD0
            }
            int state = ram[State];
            if (state > 1)
                throw new NotSupportedException($"Menu 3 state $05C9 = {state:X2} is outside the 05:8DCC table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x8DCC, state);              // 8DC6..8DC9 JSR EC8F
            if (state == 0)                                                     // 8DFD
            {
                if (ram[0x5B2] >= 0x80) ram[State]++;
            }
            else                                                                // 8E08
            {
                int fade = ram[0x5B2];
                if (fade >= 0x80)
                {
                    if ((fade & 0x40) != 0) { ram[0x59] = 4; return; }          // 8E0D..8E12: 8F73, RTS
                    if ((ram[0x08] & 0x10) != 0)                                // 8E15..8E20
                    {
                        ClassicSoundEffects.Request(ram, 0x33, rom);
                        ClassicFade.StartOut(ram);                              // C044 -> D047
                    }
                    else if ((ram[0x300] & 0x0F) == 0 && --ram[0x5D2] >= 0x80)  // 8E26..8E30
                        ClassicFade.StartOut(ram);                              // 8E20
                }
            }
            Display(ram, rom);                                                  // 8E32
        }

        // 8E32: objects (8EE5), sprites (8014), fade step (D073).
        private static void Display(Span<byte> ram, ClassicPrgRom rom)
        {
            foreach (int x in Objects)                                          // 8EE5..8EF8
            {
                Move(ram, rom, x);                                              // 8EFF
                ClassicSpriteOrder.Append(ram, x, rom);                         // C065 -> EB8C
            }
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 8E35 JSR 8014
            ClassicSpriteVisibility.Update(ram);
            ClassicFade.Step(ram, rom);                                         // 8E38 C05C -> D073
        }

        /// <summary>05:8DD0: sprite banks $28..$2B, EE9A, $055D/$055F := 0, $05D2 := $38, figures (8E3C), the screen
        /// (8F79), sound 8.</summary>
        internal static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x5B8] = 0x28; ram[0x5B9] = 0x29; ram[0x5BA] = 0x2A; ram[0x5BB] = 0x2B;   // 8DD0..8DDE
            ClassicNmi.SpriteBanks(ram);                                        // 8DE1 C00B -> EE9A
            ram[0x55D] = ram[0x55F] = 0;                                        // 8DE4..8DE9
            ram[0x5D2] = 0x38;                                                  // 8DEC..8DEE
            Figures(ram, rom);                                                  // 8DF1 JSR 8E3C
            Draw(ram, rom);                                                     // 8DF4 JSR 8F79
            ClassicSoundEffects.Request(ram, 0x08, rom);                        // 8DF7..8DF9
        }

        // 8E3C: objects $0C, 0, 1, 3 — the two teams' palettes ($05AE/$05AF) and animations (objects $0C, 0) from
        // 05:8EC3/8EB3 by team; $61,Y := 6; positions 05:8ED5[4i]; object 3 follows object 1 ($045C = 1); object 1's
        // movement and the palettes $05B0/$05B1 from 05:8EA4[3 · $0529].
        private static void Figures(Span<byte> ram, ClassicPrgRom rom)
        {
            for (int i = 0; i < 4; i++)
            {
                ram[0x43] = (byte)i;
                int y = Objects[i];
                if (i < 2)
                {
                    int team = ram[0x52C + i] & 0x0F;
                    ram[0x5AE + i] = Bank05(rom, 0x8EC3 + team);
                    ram[0x74 + y] = Bank05(rom, 0x8EB3 + team);
                }
                ram[0x61 + y] = 6;
                int t = i << 2;
                ram[0x314 + y] = Bank05(rom, 0x8ED5 + t);
                ram[0x327 + y] = Bank05(rom, 0x8ED6 + t);
                ram[0x34D + y] = Bank05(rom, 0x8ED7 + t);
                ram[0x360 + y] = Bank05(rom, 0x8ED8 + t);
            }
            ram[0x45C] = 1;                                                     // 8E84..8E86
            int k = (((ram[0x529] << 1) & 0xFF) + ram[0x529] + (ram[0x529] >> 7)) & 0xFF;   // 8E89..8E90: ASL, ADC (carry of the ASL)
            ram[0x45A] = ReadIndexed(ram, rom, 0x8EA4, k);
            ram[0x5B0] = ReadIndexed(ram, rom, 0x8EA5, k);
            ram[0x5B1] = ReadIndexed(ram, rom, 0x8EA6, k);
        }

        // 8F79: rendering off (ECA9, EE71, ECC1), background palettes $05AC/$05AD and $05BD from 05:8FAF by team,
        // the name blocks (BE9F, BEFA), rendering on (ECCB, EE65).
        private static void Draw(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicScreenLoad.WaitForNmi(ram);                                  // C011 -> ECA9
            ram[0x4C] &= 0x7F;                                                  // C017 -> EE71
            ram[0x4D] &= 0xE7;                                                  // C01D -> ECC1
            ram[0x1C] = 0;                                                      // 8F82..8F84
            for (int x = 0; x < 2; x++)
            {
                int y = ((ram[0x52C + x] & 0x0F) << 1) & 0xFF;
                ram[0x5AC + x] = Bank05(rom, 0x8FAF + y);
                ram[0x5BD] = Bank05(rom, 0x8FB0 + y);
            }
            TeamNames(ram, rom);                                                // 8F9E JSR BE9F
            Opponent(ram, rom);                                                 // 8FA1 JSR BEFA
            ram[0x4D] |= 0x18;                                                  // C01A -> ECCB
            ram[0x4C] |= 0x80;                                                  // C014 -> EE65
        }

        // BE9F: team X = 1, 0: 9 rows of 7 bytes from CHR 05:BEDA[team] to 05:BED6[X] ($20E5 / $20F4); then EE9A.
        private static void TeamNames(Span<byte> ram, ClassicPrgRom rom)
        {
            for (int x = 1; x >= 0; x--)
            {
                ram[0x2B] = (byte)x;
                int y = ((ram[0x52C + x] & 0x0F) << 1) & 0xFF;
                ram[0x2C] = Bank05(rom, 0xBEDA + y);
                ram[0x2D] = Bank05(rom, 0xBEDB + y);
                ram[0x2E] = Bank05(rom, 0xBED6 + 2 * x);
                ram[0x2F] = Bank05(rom, 0xBED7 + 2 * x);
                ram[0x30] = 7;
                ram[0x31] = 9;
                ClassicMenuScreen8.Copy(ram, rom);                              // BE34
            }
            ram[0x2B] = 0xFF;                                                   // DEC $2B / BPL
            ClassicNmi.SpriteBanks(ram);                                        // BED2 C00B -> EE9A
        }

        // BEFA: 2 rows of 24 bytes from CHR 05:BF20[$0529] to $2044; then EE9A.
        private static void Opponent(Span<byte> ram, ClassicPrgRom rom)
        {
            int y = (ram[0x529] << 1) & 0xFF;
            ram[0x2C] = ReadIndexed(ram, rom, 0xBF20, y);
            ram[0x2D] = ReadIndexed(ram, rom, 0xBF21, y);
            ram[0x2E] = 0x44; ram[0x2F] = 0x20; ram[0x30] = 0x18; ram[0x31] = 0x02;
            ClassicMenuScreen8.Copy(ram, rom);                                  // BE34
            ClassicNmi.SpriteBanks(ram);                                        // BF1C C00B -> EE9A
        }

        // 8EFF: 05:8F05[movement & $7F]: 0 nothing, 1 follow (8F10), 2..4 walk (8F40).
        private static void Move(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            int m = ram[Movement + x] & 0x7F;
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0x8F05, m);
            switch (m)
            {
                case 0: return;                                                 // 8F0F
                case 1: Follow(ram, x); return;                                 // 8F10
                case 2: case 3: case 4: Walk(ram, rom, x); return;              // 8F40
                default: throw new NotSupportedException($"Menu 3 movement ${m:X2} is outside the 05:8F05 table.");
            }
        }

        // 8F10: object X takes object X − 2's position (X/Y/Z, lo and hi) and its animation + 1.
        private static void Follow(Span<byte> ram, int x)
        {
            int y = (x - 2) & 0xFF;
            foreach (int a in new[] { 0x314, 0x327, 0x34D, 0x360, 0x386, 0x399 }) ram[a + x] = ram[a + y];
            ram[0x74 + x] = (byte)(ram[0x74 + y] + 1);
        }

        // 8F40: first call sets bit 7 and clears the animation timer/frame; script 05:8FE2 (8FCF); speed X from
        // 05:8F6D[2 · (movement − 2)]; far $06 (06:8000 → 9B95, position += speed).
        private static void Walk(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            if (ram[Movement + x] < 0x80)
            {
                ram[Movement + x] |= 0x80;
                ram[0x87 + x] = ram[0x94 + x] = 0;
            }
            ram[0x30] = Bank05(rom, 0x8FE0);                                    // 8FCF: $30/$31 = word at 05:8FE0
            ram[0x31] = Bank05(rom, 0x8FE1);
            ClassicAnimationScript.Run(ram, x, ram[Movement + x], rom, 5, NoEnd);   // C056 -> CEBD
            int y = (((ram[Movement + x] - 2) & 0xFF) << 1) & 0xFF;
            ram[0x3E8 + x] = ReadIndexed(ram, rom, 0x8F6D, y);
            ram[0x3F6 + x] = ReadIndexed(ram, rom, 0x8F6E, y);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x06);                     // 8F69 JSR 801E
            ClassicMotionIntegrator.Integrate(ram, x);
        }

        // The walk scripts (05:8FED, 8FEF, 8FF4) loop with $FE; $FF would JMP ($32), which 8FCF does not set.
        private static void NoEnd(Span<byte> ram, int x, ClassicPrgRom rom) =>
            throw new NotSupportedException("Menu 3 animation script reached $FF (JMP ($32) with $32/$33 unset).");

        private static byte ReadIndexed(Span<byte> ram, ClassicPrgRom rom, int table, int y) =>
            ClassicHalfTimeMenu.Read(ram, rom, table + y);

        private static byte Bank05(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(5, (ushort)address));
    }
}
