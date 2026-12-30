using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Title sub-screen A (02:ACBD after Start): the "push start" text, the scripted kick ($95 states 02:AD17, AD28,
    /// AD3B), input routing, the kick animation and sprites; Start/Select opens the menus (screen 2, sub-screen 0,
    /// sound $33), the demo timer goes to the attract demo (sub-screen 4) — E3.3.e.1.d.
    /// <para>Sub-screen 7 (the same handler after the attract demo) runs the demo's kick scripts 02:AEF7 instead of
    /// AD17..AD3B and keeps the demo timer running (E3.3.e.1.p).</para>
    /// </summary>
    public static class ClassicTitleMenuEntry
    {
        /// <summary>02:ACBD for sub-screens A and 7.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            PushStartText(ram, rom);                                            // ACBD JSR AE9B
            KickScript(ram, rom);                                               // ACC0 JSR ACF8
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x17);                     // ACC3 JSR AA20 (far $17 = 04:B4B2)
            ClassicInputDispatcher.Route(ram, rom);
            ClassicTitleExit.Kick(ram, rom);                                    // ACC6 JSR AA2F (far $1C)
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);                     // ACC9 JSR AA1B (far $14)
            ClassicSpriteVisibility.Update(ram);
            int input = ClassicTitleSetup.PromptInput(ram);                     // ACCC JSR AE7C
            if ((input & 0x80) != 0)                                            // ACCF BMI ACD7
            {
                cpu.Attract = 0;                                               // ACD7
                ClassicSoundEffects.Request(ram, 0x33, rom);                    // ACDC JSR C2E4
                cpu.Screen = 0x02;                                             // ACE1 menus
                cpu.Subscreen = 0x00;                                          // ACE5..ACE7
            }
            else if ((input & 0x40) != 0)                                       // ACD1 BVC ACF7
            {
                cpu.Subscreen = 0x04;                                          // ACD3..ACE7 attract demo
            }
            else return;
            ClassicFade.StartOut(ram);                                          // ACE9 JSR D047
            cpu.FadeSpeed = 0x04;                                              // ACEC
            ClassicTitleSetup.FadeOutToEnd(ram, rom);                           // ACF1 JSR D062
            ClassicTitleSetup.WaitFrames(ram);                                  // ACF4 JSR AE3D
        }

        /// <summary>02:AE9B: 18 tiles of 02:AEE5 to $22C6 (or blanks when $0300 bit 2 is set, the blink), and one
        /// tile ($DA or 0) to $22AD, through the VRAM queues.</summary>
        internal static void PushStartText(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            bool blank = (cpu.Frame & 0x04) != 0;                              // AE9F..AEA4
            scratch[0x1C] = blank ? (byte)0 : (byte)0xDA;
            for (int x = 0; x < 0x12; x++) menu.First.Tile(x) = blank ? (byte)0 : Bank02(rom, 0xAEE5 + x);   // AEAA..AEC3
            menu.Second.Tile(0) = scratch[0x1C];                                // AEC5
            menu.First.Length = 0x12;                                           // AECA
            menu.Second.Length = 0x01;                                          // AECD
            menu.First.AddressLow = 0xC6;                                       // AED2
            menu.Second.AddressLow = 0xAD;                                      // AED7
            menu.Second.AddressHigh = menu.First.AddressHigh = 0x22;            // AEDC..AEE1
        }

        /// <summary>02:ACF8 for sub-screen A: demo timer held ($0589 = $80), then state $95 through 07:EC8F (table
        /// 02:AD11; EC8F leaves the handler address in $0C/$0D).</summary>
        internal static void KickScript(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            var scratch = cpu.Scratch;
            if (cpu.Subscreen < 0x08)                                          // ACF8..ACFC: sub-screen 7
            {
                cpu.PadPress(0) &= 0x30;                                       // ACFE..AD02
                DemoKick(ram, rom);                                             // AD04 JMP AEF7
                return;
            }
            menu.TimerLow = 0x80;                                               // AD07..AD09
            int state = menu.ScriptStep;
            if (state > 2)
                throw new NotSupportedException($"02:ACF8 state ${state:X2} is past the table 02:AD11 (three entries).");
            int entry = 0xAD11 + state * 2;                                     // AD0C JSR EC8F
            scratch[0x0C] = Bank02(rom, entry);
            scratch[0x0D] = Bank02(rom, entry + 1);
            switch (state)
            {
                case 0:                                                         // AD17: wait for the player to be on screen
                    cpu.PadPress(0) &= 0x30;                                   // JSR AD91
                    cpu.PadHold(0) = cpu.PadPress(0);
                    if (cpu.Slot(0).XHigh != 0 || cpu.Slot(0).XLow < 0x20) return;   // AD1A..AD24
                    menu.ScriptStep++;                                          // AD38
                    return;
                case 1:                                                         // AD28: run until X $70 or a key
                    if (cpu.PadPress(0) == 0)
                    {
                        if (cpu.Slot(0).XLow < 0x70) return;                   // AD2C..AD31
                        cpu.Slot(0).Movement = 0x01;                           // AD33
                    }
                    menu.ScriptStep++;                                          // AD38
                    return;
                default:                                                        // AD3B
                    Hold(ram);
                    return;
            }
        }

        // AD3B..AD90: keep player 0 between X $20 and $E0 (stopping movement $21 at the edge); when the ball is not
        // carried ($0492 bit 6) and has left the screen to the left, kick it back (movement 6, speed ±2).
        private static void Hold(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            int x = cpu.Slot(0).XLow;
            int edge = -1;
            if (x >= 0xE0) edge = 0xE0;                                         // AD3B..AD42
            else if (x < 0x20) edge = 0x20;                                     // AD44..AD48
            if (edge >= 0)
            {
                cpu.Slot(0).XLow = (byte)edge;                                 // AD4A
                if ((cpu.Slot(0).Movement & 0x7F) == 0x21) cpu.Slot(0).Movement = 0x01;   // AD4D..AD58
            }
            if ((cpu.Ball.StateFlags & 0x40) != 0) return;                     // AD5B..AD60
            int speed = 0x02;                                                   // AD62
            int high = cpu.Ball.XHigh;
            if (high == 0)
            {
                if (cpu.Ball.XLow >= 0x08) return;                             // AD69..AD6E
            }
            else if (high < 0x80) speed = 0xFE;                                 // AD72..AD74
            cpu.Ball.GravityHigh = 0;                                          // AD76..AD7B
            cpu.Ball.VelocityXLow = 0;
            cpu.Ball.VelocityXHigh = (byte)speed;                              // AD7E
            cpu.Ball.VelocityZHigh = 0x02;                                     // AD81
            cpu.Ball.GravityLow = 0x80;                                        // AD86
            cpu.Ball.Movement = 0x06;                                          // AD8B
        }

        /// <summary>02:AEF7: the kick script $9E (02:AEFC: 0/1 AF04, 2 AF96, 3 AFF4), each stepped by $95 through
        /// 07:EC8F (the inner handler's address stays in $0C/$0D).</summary>
        internal static void DemoKick(Span<byte> ram, ClassicPrgRom rom)
        {
            var menu = new ClassicMenuState(ram);
            var scratch = ClassicImage.From(ram).Scratch;
            int script = menu.Script;
            if (script > 3) throw new NotSupportedException($"02:AEF7 script ${script:X2} is past the table 02:AEFC (four entries).");
            int state = menu.ScriptStep;
            int table = script <= 1 ? 0xAF09 : script == 2 ? 0xAF9B : 0xAFF9;
            int count = script <= 1 ? 7 : script == 2 ? 5 : 3;
            if (state >= count) throw new NotSupportedException($"02:AEF7 script {script} state ${state:X2} is past its table 02:{table:X4}.");
            int entry = table + ((state << 1) & 0xFF);                          // AEF9 / AF06 / AF98 / AFF6 JSR EC8F
            scratch[0x0C] = Bank02(rom, entry);
            scratch[0x0D] = Bank02(rom, entry + 1);
            if (script <= 1) Script0(ram, rom, state);
            else if (script == 2) Script2(ram, state);
            else Script3(ram, state);
        }

        // AF04 (scripts 0 and 1)
        private static void Script0(Span<byte> ram, ClassicPrgRom rom, int state)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            switch (state)
            {
                case 0:                                                         // AF17: player 0 right of $82
                    if (cpu.Slot(0).XHigh != 0 || cpu.Slot(0).XLow < 0x82) return;
                    cpu.Slot(0).Movement = 0x01;
                    menu.ScriptStep++;                                          // AF28
                    return;
                case 1:                                                         // AF2B
                    cpu.Slot(0).Movement = 0x0E;
                    menu.ScriptStep++;
                    return;
                case 2:                                                         // AF32: the next target height and ball speed
                    NesRandom.Next(ram);                                        // AF32 JSR C005
                    if (cpu.Ball.ZLow < 0x40) return;                          // AF35..AF3A
                    if (menu.ScriptCounter >= 0x08) menu.ScriptStep++;          // AF3C..AF42
                    int y = (NesRandom.Next(ram) & 0x03) << 1;                  // AF44..AF4A
                    if (menu.ScriptCounter == 0) y += 2;                        // AF4B..AF50
                    menu.TargetHeight = Bank02(rom, 0xAF60 + y);                // AF51..AF59
                    cpu.Slot(0).Facing = Bank02(rom, 0xAF61 + y);
                    menu.ScriptCounter++;                                       // AF5C
                    if (menu.ScriptCounter != 0) menu.ScriptStep++;             // AF5E BNE AF28
                    return;
                case 3:                                                         // AF6A: A once the ball is below $96
                    if (cpu.Ball.ZLow >= menu.TargetHeight) return;
                    Press(ram, 0x80);                                           // AD9A
                    menu.ScriptStep = 0x02;
                    return;
                case 4:                                                         // AF7B: B once the ball is below $96
                    if (cpu.Ball.ZLow >= menu.TargetHeight) return;
                    Press(ram, 0x40);
                    menu.ScriptStep++;
                    return;
                case 5:                                                         // AF8A: ball on the second screen
                    if (cpu.Ball.XHigh == 0) return;
                    cpu.Slot(0).Movement = 0x21;
                    menu.ScriptStep++;
                    return;
                default: return;                                                // AF2A
            }
        }

        // AF96 (script 2)
        private static void Script2(Span<byte> ram, int state)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            switch (state)
            {
                case 0:                                                         // AFA5: A+B at X $50
                    if (cpu.Slot(0).XHigh != 0 || cpu.Slot(0).XLow < 0x50) return;
                    Press(ram, 0xC0);
                    menu.ScriptStep++;                                          // AFB6
                    return;
                case 1:                                                         // AFB9
                    if (cpu.Slot(0).Movement != 0x81) return;
                    cpu.Slot(0).Movement = 0x21;
                    menu.ScriptStep++;
                    return;
                case 2:                                                         // AFC7: two runs to the right edge
                    if (menu.ScriptCounter >= 0x02) { menu.ScriptStep = 0x04; return; }   // AFDD
                    if (cpu.Slot(0).XLow < 0xE0) return;
                    cpu.Slot(0).Facing = 0x80;
                    menu.ScriptCounter++;
                    if (menu.ScriptCounter != 0) menu.ScriptStep++;             // AFDB BNE AFB6
                    return;
                case 3:                                                         // AFE2: back at the left edge
                    if (cpu.Slot(0).XLow >= 0x20) return;
                    cpu.Slot(0).Facing = 0x00;
                    menu.ScriptStep = 0x02;
                    return;
                default: return;                                                // AFB8
            }
        }

        // AFF4 (script 3)
        private static void Script3(Span<byte> ram, int state)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            switch (state)
            {
                case 0:                                                         // AFFF: hold right until the ball is at $F0
                    cpu.PadHold(0) = 0x01;
                    if (cpu.Ball.XLow < 0xF0) return;
                    cpu.Ball.VelocityZHigh = 0x02;                             // B00A..B011
                    cpu.Ball.VelocityXHigh = 0xFE;
                    menu.ScriptStep++;                                          // B014
                    return;
                case 1:                                                         // B017
                    cpu.PadHold(0) = 0x01;
                    if (cpu.Slot(0).XHigh == 0 || cpu.Slot(0).XLow < 0x60) return;
                    cpu.Slot(0).Facing = 0x80;
                    menu.ScriptStep++;                                          // B02C BNE B014
                    return;
                default:                                                        // B02E: hold left
                    cpu.PadHold(0) = 0x02;
                    return;
            }
        }

        // AD9A: a scripted button press: $08 |= A, $04 = $08.
        private static void Press(Span<byte> ram, byte buttons)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            scratch[0x1C] = buttons;
            cpu.PadPress(0) |= buttons;
            cpu.PadHold(0) = cpu.PadPress(0);
        }

        private static byte Bank02(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(2, (ushort)address));
    }
}
