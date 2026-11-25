using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Menu sub-screen $0E of far $12 (05:B2B2 via 80D3) — E3.3.e.1.n: the dispatcher after menu 1's Start and,
    /// with <c>$054A</c> bit 7 set, the result tally after a match (B3DE). A fresh entry decides:
    /// <list type="bullet">
    /// <item><c>$054A</c> bit 7 clear: <c>$59</c> := $0F, BB47;</item>
    /// <item>else B3DE, then <c>$0555</c> &lt; $46 or <c>$0558</c> &lt; $10: <c>$59</c> := 2, BB47;
    /// <c>$0558</c> ≥ $24: B3BD (<c>$054A</c> := 0, <c>$5B</c> := 3, <c>$57</c> bits 0..1 at least 1, <c>$59</c> := $0F, BB47);
    /// otherwise the screen opens (80DF, B2F0).</item>
    /// </list>
    /// Open screen: states <c>$05C9</c> (05:B2EC) 0 (B32F) fade-in, 1 (B345) a two-entry choice (A/Start: fade out,
    /// entry 0 → B3BD, entry 1 → <c>$59</c> := 2; B selects entry 1; directions toggle).
    /// Gameplay meaning (continue / final stage after enough wins) is a hypothesis.
    /// </summary>
    public static class ClassicMenuScreen0E
    {
        private const int State = 0x5C9, Cursor = 0x5CA, Code = 0x5CD;

        /// <summary>05:B2B2, entered from far $12 (8055 → 80D3) after its dispatch.</summary>
        public static void Step(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (ram[0x59] < 0x80)                                               // B2B2..B2B4
            {
                if (ram[0x54A] < 0x80) { Next(ram, rom, 0); return; }           // B2B6..B2BD
                Tally(ram, rom);                                                // B2C0 JSR B3DE
                if (ram[0x555] < 0x46) { Next(ram, rom, 1); return; }           // B2C3..B2C8, B2D8
                if (ram[0x558] >= 0x24) { Final(ram, rom); return; }            // B2CA..B2D1
                if (ram[0x558] < 0x10) { Next(ram, rom, 1); return; }           // B2D4..B2D6, B2D8
                ClassicHalfTimeMenu.Enter(ram, rom);                            // B2DD JSR 80DF
                Setup(ram, rom);                                                // B2E0 JSR B2F0
            }
            ClassicHalfTimeMenu.Tables(ram, rom, 0xB3A6);                       // B2E3 JSR B3A3 -> 8205
            int state = ram[State];
            if (state > 1)
                throw new NotSupportedException($"Menu E state $05C9 = {state:X2} is outside the 05:B2EC table.");
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xB2EC, state);              // B2E6..B2E9 JSR EC8F
            if (state == 0)                                                     // B32F
            {
                if (ram[0x5B2] >= 0x80) ram[State]++;
                ClassicFade.Step(ram, rom);                                     // B337 C05C -> D073
                Ball(ram, rom);                                                 // B33A..B33F
                return;
            }
            Choose(ram, rom);
        }

        // B345
        private static void Choose(Span<byte> ram, ClassicPrgRom rom)
        {
            if (ram[Cursor] >= 0x80) ram[Cursor] = 0;                           // B347..B34E
            ClassicHalfTimeMenu.Button(ram);                                    // B353 JSR 817E
            int code = ram[Code] < 5 ? ram[Code] : 5;                           // B356 JSR 81D3
            ClassicHalfTimeMenu.Dispatch(ram, rom, 0xB35C, code);               // B359 JSR EC8F
            switch (code)
            {
                case 1:
                case 3:                                                         // B368
                    ClassicSoundEffects.Request(ram, 0x33, rom);
                    Leave(ram, rom);                                            // B36D JSR B3B2
                    break;
                case 4:                                                         // B373
                    ClassicSoundEffects.Request(ram, 0x34, rom);
                    ram[Cursor] = 1;
                    break;
                case 5:                                                         // B380
                    ClassicSoundEffects.Request(ram, 0x32, rom);
                    ram[Cursor] ^= 1;
                    break;
            }
            ClassicHalfTimeMenu.Cursor(ram, rom, 0);                            // B38D..B38F JSR 822A
            ClassicHalfTimeMenu.Blink(ram, 0, 0);                               // B392..B394 JSR 828D
            ClassicSpriteOrder.Append(ram, 0, rom);                             // B397 C065 -> EB8C
            Ball(ram, rom);                                                     // B39A..B39F
        }

        // EB8C for object $0C, far $14 (8014).
        private static void Ball(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicSpriteOrder.Append(ram, 0x0C, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);
            ClassicSpriteVisibility.Update(ram);
        }

        // B3B2: fade out (D047, D062), then entry 1 → B3D3 with Y = 1, entry 0 → B3BD.
        private static void Leave(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicFade.StartOut(ram);                                          // B3B2 C044 -> D047
            ClassicTitleSetup.FadeOutToEnd(ram, rom);                           // B3B5 C04A -> D062
            int y = ram[Cursor];                                                // B3B8..B3BB
            if (y != 0) Next(ram, rom, y);
            else Final(ram, rom);
        }

        // B3BD
        private static void Final(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x54A] = 0;                                                     // B3BD..B3BF
            ram[0x5B] = 3;                                                      // B3C3..B3C5
            if ((ram[0x57] & 0x03) == 0) ram[0x57] |= 0x01;                     // B3C7..B3D1
            Next(ram, rom, 0);
        }

        // B3D3: $59 = 05:B3DC[Y] ($0F, $02, then code), BB47.
        private static void Next(Span<byte> ram, ClassicPrgRom rom, int y)
        {
            ram[0x59] = ClassicHalfTimeMenu.Read(ram, rom, 0xB3DC + y);
            ClassicStartReset.Initialize(ram, rom);                             // B3D8 JSR BB47
        }

        /// <summary>05:B2F0: cursor off, $6D := 4, $61 := 5, $052C := 0, sprite palette $05AE and ball animation $80
        /// := 7, sprite banks $26/$27 and $2F, EE9A, the ball at ($C8, $A0), the results screen (8947), sound $0A.</summary>
        internal static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[Cursor] = 0xFF;                                                 // B2F0..B2F2
            ram[0x6D] = 0x04;                                                   // B2F5..B2F7
            ram[0x61] = 0x05;                                                   // B2FA..B2FB
            ram[0x52C] = 0x00;                                                  // B2FE..B300
            ram[0x5AE] = ram[0x80] = 0x07;                                      // B303..B308
            ram[0x5B8] = 0x26;                                                  // B30B..B311
            ram[0x5B9] = 0x27;
            ram[0x5BB] = 0x2F;                                                  // B314..B316
            ram[0x4E] = 5;                                                      // B319 C00B -> EE9A
            ram[0x320] = 0xC8;                                                  // B31C..B323
            ram[0x359] = 0xA0;
            ClassicMenuScreen9.DrawResults(ram, rom);                           // B326 JSR 8947
            ClassicSoundEffects.Request(ram, 0x0A, rom);                        // B329..B32B
        }

        /// <summary>05:B3DE, after a match (<c>$052A</c> | <c>$052B</c> bit 0): entry Y = team − team/4 − 1 of the chosen
        /// team <c>$052D</c> &amp; $0F; <c>$053E</c>,Y + 1 and <c>$0556</c> + 1; when the scores <c>$052E</c>/<c>$052F</c>
        /// differ: lost → <c>$0557</c> + 1 (saturating at $FF), won → <c>$053E</c>,Y |= 05:B465[count], <c>$0558</c> + 1 and
        /// <c>$0555</c> += (05:B46C[team] &gt;&gt; 2·m &amp; 05:B469[m]) + 2 + m, m = <c>$57</c> &amp; 3 (saturating at $FF).</summary>
        internal static void Tally(Span<byte> ram, ClassicPrgRom rom)
        {
            if (((ram[0x52A] | ram[0x52B]) & 0x01) == 0) return;                // B3DE..B3E6
            int team = ram[0x52D] & 0x0F;
            ram[0x1C] = (byte)(team >> 2);                                      // B3E8..B3EF
            int y = (team - ram[0x1C] - 1) & 0xFF;                              // B3F1..B3F9: CLC, SBC
            ram[0x53E + y]++;                                                   // B3FA..B400 (wraps from $053E+$FF: $063D)
            ram[0x556]++;                                                       // B403
            if (ram[0x52E] == ram[0x52F]) return;                               // B406..B40C
            if (ram[0x52E] < ram[0x52F])                                        // B40E BCS: lost
            {
                if (ram[0x557] != 0xFF) ram[0x557]++;                           // B410..B418
                return;
            }
            ram[0x53E + y] |= ClassicHalfTimeMenu.Read(ram, rom, 0xB465 + (ram[0x53E + y] & 0x03));   // B41E..B42A
            ram[0x558]++;                                                       // B42D
            ram[0x1C] = ClassicHalfTimeMenu.Read(ram, rom, 0xB46C + team);      // B430..B439
            int m = ram[0x57] & 0x03;
            ram[0x1E] = (byte)m;                                                // B43B..B43F
            ram[0x1D] = ClassicHalfTimeMenu.Read(ram, rom, 0xB469 + m);         // B441..B445
            for (int i = 0; i < m; i++) ram[0x1C] >>= 2;                        // B447..B44E
            int sum = (ram[0x1C] & ram[0x1D]) + 2 + m + ram[0x555];             // B451..B45A (no carry before the last ADC)
            ram[0x555] = sum > 0xFF ? (byte)0xFF : (byte)sum;                   // B45D..B461
        }
    }
}
