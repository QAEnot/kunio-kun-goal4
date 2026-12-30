using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Helpers of menu sub-screen 1 (screen 2, 05:8338) — E3.3.e.1.f: the setup 05:8355, the state tables 05:8593
    /// (8205 over 05:8596), the mode ↔ cursor conversions 05:860C, 863A, 8673, 868F, and the password decoder
    /// 05:B913 (with B9AF, B9BD, B98D). Far $1D (06:BDFC) is the menu's object step: players 1 and 0 and the ball,
    /// their movements every fourth call.
    /// </summary>
    public static class ClassicMenu1Helpers
    {
        /// <summary>05:8355: cursor off, both teams' menu state and the password cleared, players/ball placed,
        /// object step (far $1D), sprites (far $14), sprite banks, sound 2.</summary>
        public static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            menu.Cursor = 0xFF;                                                 // 8355
            menu.Team = 0;                                                      // 835A..8371
            cpu.Slot(0).SpriteSet = cpu.Slot(1).SpriteSet = 0;
            cpu.Team(0).SideFlags = cpu.Team(1).SideFlags = cpu.Team(0).Identity = cpu.Team(1).Identity = 0;
            cpu.Slot(0).Face = 0;
            cpu.Slot(2).SpriteSet = 0x05;                                      // 8374
            cpu.Ball.SpriteSet = 0x01;                                         // 8379..8387
            cpu.SpritePalette(0) = cpu.SpritePalette(1) = 0x01;
            cpu.Slot(0).Movement = 0x01;
            cpu.Ball.Movement = 0x01;
            cpu.Slot(0).XLow = 0x80;                                           // 838A..839B
            cpu.Ball.XLow = 0x8C;
            cpu.Slot(0).YLow = 0xA4;
            cpu.Ball.YLow = 0xA5;
            Objects(ram, rom);                                                  // 839E JSR 8041 (far $1D)
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // 83A1 JSR 8014 (far $14)
            ClassicSpriteVisibility.Update(ram);
            cpu.SpriteBank(0) = 0x26;                                          // 83A4..83B4
            cpu.SpriteBank(1) = 0x27;
            cpu.SpriteBank(2) = 0x20;
            cpu.SpriteBank(3) = 0x09;
            ClassicNmi.SpriteBanks(ram);                                        // 83B7 JSR EE9A
            ClassicSoundEffects.Request(ram, 0x02, rom);                        // 83BA JSR C2E4
            for (int x = 9; x >= 0; x--) menu.Password(x) = 0;                  // 83BF..83C7 password
        }

        /// <summary>05:8593: <c>JSR 8205</c> with the table 05:8596 ($30/$31, $2C..$2F from [$05C9 · 4]).</summary>
        public static void Tables(Span<byte> ram, ClassicPrgRom rom) => ClassicHalfTimeMenu.Tables(ram, rom, 0x8596);

        /// <summary>05:860C: the highest set bit of $57's top four bits gives the cursor $05CA (7 → 0, 6 → 1, 5 → 2,
        /// 4 → 3); none sets $57 := 1 and the cursor to 0.</summary>
        public static void CursorFromMode(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            int a = cpu.Mode;
            int cursor;
            if ((a & 0x80) != 0) cursor = 0;                                    // 860C..8612
            else if ((a & 0x40) != 0) cursor = 1;                               // 8615..861A
            else if ((a & 0x20) != 0) cursor = 2;                               // 861D..8623
            else if ((a & 0x10) != 0) cursor = 3;                               // 8626..862B
            else { cpu.Mode = 0x01; cursor = 0; }                              // 862E..8632
            menu.Cursor = (byte)(cursor & 0x07);                                // 8634..8636
        }

        /// <summary>05:863A: $5D := 1 when 0; Y = position of $57's highest set bit counted from bit 7; the cursor
        /// $05CA = 05:865B[Y · 4 + $5D − 1]. $57 = 0 loops forever in the original (throws).</summary>
        public static void CursorFromModeAndSide(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (cpu.PadCount == 0) cpu.PadCount = 0x01;                       // 863A..8640
            int a = cpu.Mode;
            if (a == 0) throw new NotSupportedException("05:8644 loops forever when $57 = 0.");
            int y = 0;
            while ((a & 0x80) == 0) { y++; a = (a << 1) & 0xFF; }               // 8642..864A
            // 864D..8653: TYA, ASL, ASL, ADC $5D (carry from the last ASL: clear, y < 8), TAY, DEY.
            int index = (((y << 2) & 0xFF) + cpu.PadCount - 1) & 0xFF;
            menu.Cursor = Bank05(rom, 0x865B + index);                          // 8654..8657
        }

        /// <summary>05:8673: $57 = ($57 &amp; $0F) | 05:8687[2 · cursor], $5D = 05:8688[2 · cursor].</summary>
        public static void ModeFromCursor(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            int y = (menu.Cursor << 1) & 0xFF;                                  // 8673..8677
            cpu.Mode = (byte)((cpu.Mode & 0x0F) | Bank05(rom, 0x8687 + y));   // 8678..867F
            cpu.PadCount = Bank05(rom, 0x8688 + y);                            // 8681..8684
        }

        /// <summary>05:868F: $5D = 05:8698[$05CA].</summary>
        public static void SideFromCursor(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            cpu.PadCount = Bank05(rom, 0x8698 + menu.Cursor);
        }

        /// <summary>
        /// 05:B913: decodes the ten password characters $046E..$0477 into $2C..$35 (each minus a key byte from
        /// 05:B9C4, which is code of the ROM, masked to 4 bits; characters 0..7 and 9 are decoded), checks the
        /// checksum (sum of $2C..$33 mod 64 against $35 · 4 | $34 &amp; 3) and on success writes $0555 = $32 · 16 | $33
        /// and the twelve 2-bit values to $053E..$0549 (| 05:B989) with their sum in $0558. Returns the carry
        /// (true = valid). $0555..$0558 are cleared first.
        /// </summary>
        public static bool DecodePassword(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            for (int y = 9; y >= 0; y--) scratch[0x2C + y] = menu.Password(y);   // B913..B91C
            cpu.LeaguePoints = menu.MatchesPlayed = cpu.LeagueWins = cpu.LeagueLosses = 0;   // B91E..B929
            scratch[0x1C] = (byte)(((scratch[0x34] & 0x0C) << 1) & 0xFF);       // B92C..B931
            for (int x = 7; x >= 0; x--) Unkey(ram, rom, x);                    // B933..B939
            Unkey(ram, rom, 9);                                                 // B93B..B93D
            Checksum(ram);                                                      // B940 JSR B98D
            scratch[0x1D] = (byte)(((scratch[0x35] & 0x0F) << 2) & 0xFF);       // B943..B949
            int check = (scratch[0x34] & 0x03) | scratch[0x1D];                 // B94B..B94F
            if (check != scratch[0x1C]) return false;                           // B951..B956
            cpu.LeaguePoints = (byte)(((scratch[0x32] << 4) & 0xFF) | scratch[0x33]);   // B958..B960
            cpu.LeagueWins = 0;                                                // B963..B965
            for (int x = 0; x < 0x0C; x++)                                      // B968..B986
            {
                int a = scratch[0x2C + (x >> 1)];
                if ((x & 1) != 0) a >>= 2;
                int value = a & 0x03;
                cpu.LeagueResult(x) = (byte)(value | Bank05(rom, 0xB989 + value));
                cpu.LeagueWins = (byte)(cpu.LeagueWins + value);
            }
            return true;
        }

        // B9AF: $2C,X -= 05:B9C4[(X & 7) | $1C], low nibble kept (B9BD gives Y).
        private static void Unkey(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            int y = (x & 0x07) | scratch[0x1C];
            scratch[0x2C + x] = (byte)((scratch[0x2C + x] - Bank05(rom, 0xB9C4 + y)) & 0x0F);
        }

        // B98D: $1C = ($2C + ... + $33) mod 64.
        private static void Checksum(Span<byte> ram)
        {
            var scratch = ClassicImage.From(ram).Scratch;
            scratch[0x1C] = 0;
            for (int y = 0; y < 8; y++) scratch[0x1C] = (byte)((scratch[0x2C + y] + scratch[0x1C]) & 0x3F);
        }

        /// <summary>Far $1D = 06:BDFC: $05E2++; players 1 and 0 (AA19, 802D and the handler, AAC8 once $05E2 ≥ 4;
        /// EB8C always), then the ball (when $05E2 ≥ 4: $05E2 := 0, AB0B, 8C9D and the handler, AB52; EB8C always).</summary>
        public static void Objects(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x1D);
            cpu.SceneTimer++;                                                  // BDFC
            for (int x = 1; x >= 0; x--)                                        // BDFF..BE15
            {
                if (cpu.SceneTimer >= 0x04)
                {
                    ClassicActionTransition.ApplyPending(ram, x, rom);          // AA19
                    Move(ram, rom, x);                                          // 802D
                    ClassicActionTransition.UpdateState(ram, x, rom);           // AAC8
                }
                ClassicSpriteOrder.Append(ram, x, rom);                         // EB8C
            }
            const int ball = 0x0C;
            if (cpu.SceneTimer >= 0x04)                                        // BE17..BE1E
            {
                cpu.SceneTimer = 0;
                ClassicActionTransition.ApplyBallRequestWithWeather(ram, ball, rom);   // AB0B
                byte lo = scratch[0x2C], hi = scratch[0x2D];
                ushort handler = ClassicBallPass.ResolveHandler(ram, ball, rom);
                scratch[0x2C] = lo; scratch[0x2D] = hi;
                if (!ClassicBallMovementTable.TryGet(handler, cpu.Slot(ball).Movement & 0x7F, out var roll))
                    throw new NotSupportedException($"Ball movement ${cpu.Slot(ball).Movement:X2} (handler ${handler:X4}) has no Core port.");
                ClassicBallPass.ResolveHandler(ram, ball, rom);                 // 8C9D
                roll!(ram, ball, rom);
                ClassicActionTransition.UpdateBallState(ram, ball, rom);        // AB52
            }
            ClassicSpriteOrder.Append(ram, ball, rom);                          // BE2E
        }

        private static void Move(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            byte lo = scratch[0x2C], hi = scratch[0x2D];
            ushort handler = ClassicActionTransition.ResolveHandler(ram, x, rom);
            scratch[0x2C] = lo; scratch[0x2D] = hi;
            if (!ClassicPlayerMovementTable.TryGet(handler, cpu.Slot(x).Movement & 0x7F, out var move))
                throw new NotSupportedException($"Player movement ${cpu.Slot(x).Movement:X2} (handler ${handler:X4}) has no Core port.");
            ClassicActionTransition.ResolveHandler(ram, x, rom);
            move!(ram, x, rom);
        }

        private static byte Bank05(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(5, (ushort)address));
    }
}
