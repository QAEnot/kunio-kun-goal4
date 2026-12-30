using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicSpriteOam
    {
        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address) =>
            ClassicCpuSpace.Read(ram, rom, address, 4);

        private static byte Indirect(Span<byte> ram, ClassicPrgRom rom, int pointer, int y)
        {
            var scratch = new ClassicImage(ram).Scratch;
            return Read(ram, rom, (scratch[pointer] | scratch[pointer + 1] << 8) + y);
        }

        /// <summary>04:8031: build OAM from the sprite list, animation tables and weather reservation.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var game = new ClassicImage(ram);
            var scratch = game.Scratch;
            if (game.MatchFlags >= 0x80) return; // 8031-8035
            game.SceneSpriteCount = 0x40; // 8036-8038
            int x = 0xFC, y = 0, a = 0, t = 0;
            bool carry = false, negative = false;
            if (game.SpriteCount == 0) goto Clear; // 803D-8041

        NextObject:
            game.SpriteCount--; // 8044
            if (game.SpriteCount >= 0x80) goto Clear; // 8046-8048
            y = game.SpriteList(game.SpriteCount) & 0x1F; // 804B-8052
            scratch[0x1C] = game.Slot(y).ScreenX; // 8053-8056
            scratch[0x1D] = game.Slot(y).LiftedY; // 8058-805B
            scratch[0x1E] = game.Slot(y).ScreenY; // 805D-8060
            scratch[0x25] = 0; // 8062-8064
            a = game.SpriteList(game.SpriteCount); // 8066-8068
            if (a >= 0x20) // 806B-806D
            {
                t = a & 0xE0; // 806F
                if (t == 0x20) goto Shadow; // 8071-8075
                if (t == 0x40) goto WideShadow; // 8078-807C
                scratch[0x25] = 0x20; // 807F-8081
                a &= 0x1F; // 8083-8086
            }
            y = a; // 8088
            t = scratch[0x1E] - scratch[0x1D]; // 8089-808C
            scratch[0x1F] = t < 0 ? (byte)((t & 0xFF) - 6) : (byte)0xFF; // 808E-8098
            scratch[0x20] = game.Slot(y).Animation; // 809A-809D
            scratch[0x21] = (byte)((((scratch[0x20] & 0x80) ^ 0x80) >> 1) | scratch[0x25]); // 809F-80A6
            scratch[0x24] = Read(ram, rom, 0x83BC + y); // 80A8-80AB
            scratch[0x22] = game.Slot(y).Face; // 80AD-80B0
            a = game.Slot(y).SpriteSet; // 80B2
            if (a == 3) goto SingleSprite; // 80B5-80B9
            y = (a << 1) & 0xFF; // 80BC-80BD
            scratch[0x3A] = Read(ram, rom, 0x83D8 + y); // 80BE-80C1
            scratch[0x3B] = Read(ram, rom, 0x83D9 + y); // 80C3-80C6
            y = (scratch[0x20] & 0x7F) << 1; // 80C8-80CD
            scratch[0x34] = Indirect(ram, rom, 0x3A, y); // 80CE-80D0
            y = (y + 1) & 0xFF; // 80D2
            scratch[0x35] = Indirect(ram, rom, 0x3A, y); // 80D3-80D5
            for (y = 1; y <= 8; y++) // 80D7-80FE
                scratch[0x2B + y] = Indirect(ram, rom, 0x34, y);
            y = 0; // 8100
            scratch[0x2B] = Indirect(ram, rom, 0x34, y); // 8102-8104

        Sprite:
            a = Indirect(ram, rom, 0x32, y); // 8106
            if (a >= scratch[0x1F]) goto Advance; // 8108-8119
            a = (a + scratch[0x1D]) & 0xFF; // 810C-810D
            if (a >= game.FixedHudLine) goto Advance; // 810F-8119
            game.OamY(x) = (byte)a; // 8113
            a = Indirect(ram, rom, 0x2C, y); // 811C
            if (a < 6) // 811E-8122
            {
                scratch[0x44] = (byte)y; // 8125
                scratch[0x36] = (byte)a; // 8127
                a = scratch[0x22]; // 8129
                carry = (a & 0x80) != 0; a = (a << 1) & 0xFF; // 812B
                a = ClassicCpuSpace.Adc(a, scratch[0x22], ref carry); // 812C
                carry = (a & 0x80) != 0; a = (a << 1) & 0xFF; // 812E
                y = ClassicCpuSpace.Adc(a, scratch[0x36], ref carry); // 812F-8131
                a = Read(ram, rom, 0x82C6 + y); // 8132
                y = scratch[0x44]; // 8135
            }
            game.OamTile(x) = (byte)a; // 813A
            game.OamAttributes(x) = (byte)((Indirect(ram, rom, 0x2E, y) ^ scratch[0x21]) | scratch[0x24]); // 813D-8143
            a = Indirect(ram, rom, 0x30, y); // 8146-814F
            if (scratch[0x20] < 0x80) a = ((a ^ 0xFF) - 7) & 0xFF; // 8151-8154
            negative = a >= 0x80; // 8156
            a = (a + scratch[0x1C]) & 0xFF; // 8158-8159 / 8166-8167
            game.OamX(x) = (byte)a; // 815B / 8169
            if (negative) // 815E-8164
            {
                if (a >= 0x80 && scratch[0x1C] < 0x80) goto Advance;
            }
            else if (a < 0x80 && scratch[0x1C] >= 0x80) goto Advance; // 816C-8170

        Emit:
            game.SceneSpriteCount--; // 8172
            x = (x - 4) & 0xFF; // 8175-8178
            if (x == 0xFC) goto Finish; // 8179-817D
        Advance:
            y = (y + 1) & 0xFF; // 8180
            if (y != scratch[0x2B]) goto Sprite; // 8181-8185
            goto NextObject; // 8188

        Clear:
            if (game.WeatherEffect == 0) // 818B-818E
            {
                do
                {
                    game.OamY(x) = 0xF8; // 8190-8192
                    x = (x - 4) & 0xFF; // 8195-8198
                } while (x != 0xFC); // 8199-819B
            }
            else
            {
                do
                {
                    game.OamY(x) = 0xF8; // 81A0-81A2
                    x = (x - 4) & 0xFF; // 81A5-81A8
                } while (x != 0xFC && x >= 0x30); // 81A9-81B1
            }
        Finish:
            if (game.SpriteCount == 0) return; // 81B4-81B6
            if (game.SpriteCount >= 0x80) { game.SpriteCount = 0; return; } // 81B8-81BE
            x = game.SpriteCount; // 81BF
            scratch[0x1C] = 0xFC; // 81C1-81C3
            do
            {
                a = game.SpriteList(x); // 81C5
                if (a >= 0x0E) // 81C8-81CA
                {
                    y = a & 0x1F; // 81CC-81CE
                    scratch[0x1F] = (byte)(y - 0x0E); // 81CF-81D2
                    scratch[0x1D] = game.Slot(y).ScreenX; // 81D4-81D7
                    a = game.Slot(y).LiftedY; // 81D9
                    if (a >= 0xC0) // 81DC-81DE
                    {
                        scratch[0x1E] = (byte)a; // 81E0
                        y = scratch[0x1C]; // 81E2
                        game.OamY(y) = (byte)(scratch[0x1E] + 0xF5); // 81E4-81E9
                        game.OamX(y) = (byte)(scratch[0x1D] + 0xFC); // 81EC-81F1
                        game.OamAttributes(y) = 1; // 81F4-81F6
                        scratch[0x44] = (byte)y; // 81F9
                        a = Read(ram, rom, 0x83D3 + scratch[0x1F]); // 81FB-81FD
                        y = scratch[0x44]; // 8200
                        game.OamTile(y) = (byte)a; // 8202
                        scratch[0x1C] = (byte)(scratch[0x1C] - 4); // 8205-820A
                    }
                }
                x--; // 820C
            } while (x >= 0); // 820D
            game.SpriteCount = 0xFF; // 820F-8211
            goto Finish; // 8213

        Shadow:
            y = 0; scratch[0x2B] = 1; // 8216-821A
            a = (scratch[0x1E] + 0xF8) & 0xFF; // 821C-821F
            if (a >= game.FixedHudLine) goto NextObject; // 8221-8225
            game.OamY(x) = (byte)a; // 8228
            game.OamTile(x) = 0xA1; // 822B-822D
            game.OamAttributes(x) = 1; // 8230-8232
            game.OamX(x) = (byte)(scratch[0x1C] + 0xFC); // 8235-823A
            goto Emit; // 823D

        WideShadow:
            a = (scratch[0x1E] + 0xF9) & 0xFF; // 8240-8243
            if (a >= game.FixedHudLine) goto NextObject; // 8245-8249
            game.OamY(x) = (byte)a; // 824C
            game.OamTile(x) = 0xB7; // 824F-8251
            game.OamAttributes(x) = 0; // 8254-8256
            game.OamX(x) = (byte)(scratch[0x1C] + 0xF8); // 8259-825E
            game.SceneSpriteCount--; // 8261
            x = (x - 4) & 0xFF; // 8264-8267
            if (x == 0xFC) goto Finish; // 8268-826C
            a = (scratch[0x1E] + 0xF9) & 0xFF; // 826F-8272
            if (a >= game.FixedHudLine) goto NextObject; // 8274-8278: cannot fail after identical first check
            game.OamY(x) = (byte)a; // 827B
            game.OamTile(x) = 0xB7; // 827E-8280
            game.OamAttributes(x) = 0x40; // 8283-8285
            game.OamX(x) = scratch[0x1C]; // 8288-828A
            y = 1; scratch[0x2B] = 2; // 828D-8291
            goto Emit; // 8293

        SingleSprite:
            y = scratch[0x20] & 0x7F; // 8296-829A
            scratch[0x24] = (byte)((y & 1) + 1); // 829B-82A0
            game.OamY(x) = (byte)(scratch[0x1D] + 0xF5); // 82A2-82A7
            game.OamTile(x) = Read(ram, rom, 0x83CE + y); // 82AA-82AD
            game.OamAttributes(x) = scratch[0x24]; // 82B0-82B2
            game.OamX(x) = (byte)(scratch[0x1C] + 0xFC); // 82B5-82BA
            y = 0; scratch[0x2B] = 1; // 82BD-82C1
            goto Emit; // 82C3
        }
    }
}
