using System;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 07:C326 → 00:BB13, literal port: the line-up before a kickoff, called by the field setup
    /// 07:CF93 (sub-screen 0). Order as in the ROM:
    /// <list type="number">
    /// <item>Controlled objects $0568..$056B from 00:BDB9 (row chosen by the top bits of $57,
    /// $5D entries); sprite banks $05B8 = 8, $05BB = 9; team byte $052D |= 00:BEF6[$052D &amp; $0F].</item>
    /// <item>far $1A (05:BDB0: sprite palettes $05AE..$05B1) and far $19 (05:BD38: sprite banks
    /// $05B9/$05BA and the face bytes $055C..$0567 from the player numbers $0532..$053D).</item>
    /// <item>When neither $052A nor $052B has bit 0, $052B++. Formation pointers $2C/$2D and
    /// $2E/$2F from 00:BDE8[($055B, possession)]; $2B = $052A; ball HP/timers cleared; $59 = 1 and
    /// $5C = $20 (formation ≠ 0) or 1.</item>
    /// <item>Movements $0459+$0E.. from 00:BDE3 with $61+X = 3 for Y = 0..$5D.</item>
    /// <item>In the $57 bit-5 mode (the score-screen series): the $05CC counter decides an early
    /// result ($59 = 9) or the controlled objects; the team bit 7 is copied into the control bytes
    /// $0650+X; $068E = 0, $068F = random (07:EE35); pointer $2E = 00:BDF8; clock reset.</item>
    /// <item>Objects 0..$0C: action/angle $FF, $61 and movement from 00:BDC9/00:BDD6, animation
    /// $7F, state, speeds, gravity and fractions 0, facing (odd objects left unless bit 5), and the
    /// position: even objects at $0200 − entry, odd objects (and every object in bit-5 mode) at
    /// $0200 + entry from the formation tables.</item>
    /// <item>Camera $05F6 = $30, followed object $03AD = $0C (or $4C), camera X from 00:BDA7,
    /// Y = $48; pad bytes $056C..$0587 cleared.</item>
    /// </list>
    /// Gameplay names (formation, possession, the bit-5 series) are working hypotheses. The bank
    /// register shadow $4E ends at 6 (07:EED3); $F6 holds far $19's table byte.
    /// </summary>
    public static class ClassicKickoffSetup
    {
        // E25.ag: extend the saved restart selector (0 kickoff, 1..3 free kicks).
        // C893 clears it on release. A single penalty never enters the $57 shootout mode.
        public const byte PenaltyRestart = 4;

        /// <summary>07:C326 with bank 06 mapped by the caller.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var pads = new ClassicPadWindow(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            AssignPads(pads, rom, cpu.Mode);

            cpu.SpriteBank(0) = 8;
            cpu.SpriteBank(3) = 9;
            var left = new ClassicTeamState(ram, 0);
            var right = new ClassicTeamState(ram, 1);
            var editRight = new ClassicTeamEditor(ram, 1);
            editRight.ApplyKickoffFlag(TeamRecord.Current(1)?.KickoffFlag ?? Bank00(rom, 0xBEF6 + right.EngineTeam));
            Palettes(ram, rom);                                                 // far $1A
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x1A);
            Faces(ram, rom);                                                    // far $19
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x19);

            if (((left.SideFlags | right.SideFlags) & 1) == 0) editRight.SetSideFlags((byte)(right.SideFlags + 1));
            bool penalty = cpu.Restart == PenaltyRestart && ClassicStepState.Current?.Rules?.Netplay == true;
            int formation = penalty ? 0 : cpu.Restart; // leave the other field players at midfield
            int y = (((formation << 1) | left.SideFlags) << 1) & 0xFF;
            cpu.Scratch[0x2C] = Bank00(rom, 0xBDE8 + y);
            cpu.Scratch[0x2D] = Bank00(rom, 0xBDE9 + y);
            y = (((formation << 1) | right.SideFlags) << 1) & 0xFF;
            cpu.Scratch[0x2E] = Bank00(rom, 0xBDE8 + y);
            cpu.Scratch[0x2F] = Bank00(rom, 0xBDE9 + y);
            cpu.Scratch[0x2B] = left.SideFlags;

            var editor = new ClassicFieldEditor(ram);
            editor.ResetBallForKickoff();
            if (cpu.Restart != 0) { cpu.MatchFlags = 0x20; cpu.Subscreen = 1; }
            else { cpu.Subscreen = 1; cpu.MatchFlags = 1; }
            // BBBE writes beyond the player and ball columns, including one extra row.
            for (int i = 0, x = 0x0E; ; i++, x++)
            {
                cpu.Slot(x).Movement = Bank00(rom, 0xBDE3 + i);
                cpu.Slot(x).SpriteSet = 3;
                if (i + 1 > pads.KickoffCount) break;
            }
            // BBD1: X >= $0F here, so no further movements are cleared.
            var field = new ClassicFieldState(ram);
            if (field.Shootout)
            {
                ClassicStepState? state = ClassicStepState.Current;
                if (state?.Rules is { } rules) Penalties.Setup(ram, rules, state);
                else Series(ram, pads);
            }
            // Resolving a shootout can clear bit 5. Placement sees the new mode.
            Objects(ram, rom, editor, field.Shootout);
            if (penalty) PlacePenalty(ram, rom);
            Camera(ram, rom, penalty, field.Shootout);
            pads.ClearGestures();                                              // BD9C
            HumanSetup.AfterSetup(ram);                                        // E6.d
        }

        // BB13..BB3F. The four-slot table is indexed by the first set mode bit.
        private static void AssignPads(ClassicPadWindow pads, ClassicPrgRom rom, byte mode)
        {
            pads.Assignments.Fill(0xFF);
            int row = 0;
            for (int top = mode & 0xF0; top != 0 && top < 0x80; top = (top << 1) & 0xFF)
                row += ClassicPadPoll.PadCount;

            byte offset = 0;
            do
            {
                pads.WriteKickoffAssignment(offset, Bank00(rom, 0xBDB9 + row + offset));
                offset++;
            } while (offset < pads.KickoffCount);
        }

        // BBE7..BCA7
        private static void Series(Span<byte> ram, ClassicPadWindow pads)
        {
            var cpu = ClassicImage.From(ram);
            ref byte counter = ref cpu.ShootoutCounter;
            if (counter >= 0x0A && (counter & 1) == 0)
            {
                if (Penalties.TryFinishPair(ram)) return;
                int c = counter & 0x0F;                                         // BC1C
                if (c >= 0x0A) c = 0;
                counter = (byte)(c | 0x80);
            }
            // BC2C
            int team = counter & 1, defending = team ^ 1;
            bool viaSecond = cpu.Mode >= 0x80 && team == 1;
            if (!viaSecond) pads.Assignments[team] = (byte)(counter & 0x0F);
            int slotToCheck = viaSecond ? 1 : (defending | 2);
            if (pads.Assignments[slotToCheck] >= 0x80)
                pads.Assignments[defending] = (byte)(defending | 0x0A);          // BC5B

            for (int x = ClassicFieldState.PlayerCount - 1; x >= 0; x--)         // BC68
            {
                cpu.Scratch[0x1C] = new ClassicTeamState(ram, x & 1).SetupControlBit;
                pads.SetCpu(x, cpu.Scratch[0x1C] != 0);
            }
            Penalties.PrepareKick(ram);
            ClassicScoreboard.EditRegulation(ram).ResetForKick(8);
        }

        // BCAA..BD54
        private static void Objects(Span<byte> ram, ClassicPrgRom rom, ClassicFieldEditor editor, bool series)
        {
            var cpu = ClassicImage.From(ram);
            int left = cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8, right = cpu.Scratch[0x2E] | cpu.Scratch[0x2F] << 8;
            for (int x = 0; x <= ClassicFieldState.BallIndex; x++)
            {
                // BCAC..BCBD. A sparse pack can fail at either table read.
                editor.SetNewAngle(x, 0xFF);
                editor.SetQueuedAction(x, 0xFF);
                editor.SetSpriteSet(x, Bank00(rom, 0xBDC9 + x));
                editor.SetMovement(x, Bank00(rom, 0xBDD6 + x));
                editor.ResetKickoffMotion(x, series ? (byte)0 : (byte)((x & 1) << 7));

                // BD10..BD4C. A mapped row can point into the very columns being
                // written. Each store must precede the following byte read.
                var slot = ram.Slice(x);
                bool subtract = (x & 1) == 0 && !series;
                int row = (subtract ? left : right) + ((x & 0xFE) << 1);
                if (subtract)
                {
                    bool carry = true;
                    FieldWord.X.WriteLow(slot, ClassicCpuSpace.Sbc(0x00, Read(ram, rom, row), ref carry));
                    FieldWord.X.WriteHigh(slot, ClassicCpuSpace.Sbc(0x02, Read(ram, rom, row + 1), ref carry));
                }
                else
                {
                    bool carry = false;
                    FieldWord.X.WriteLow(slot, ClassicCpuSpace.Adc(0x00, Read(ram, rom, row), ref carry));
                    FieldWord.X.WriteHigh(slot, ClassicCpuSpace.Adc(0x02, Read(ram, rom, row + 1), ref carry));
                }
                FieldWord.Y.WriteLow(slot, Read(ram, rom, row + 2));
                FieldWord.Y.WriteHigh(slot, Read(ram, rom, row + 3));
            }
            if (series && ClassicStepState.Current?.Rules != null) Penalties.Spot(ram);
        }

        /// <summary>A single penalty goes to the first human in formation order (keeper last),
        /// or the usual free-kick taker on an AI side. $052A bit 0 marks the defending left side.</summary>
        public static int PenaltyKicker(ReadOnlySpan<byte> ram, HumanControl? humans)
        {
            int side = ClassicTeamState.KickingSide(ram);
            if (humans != null)
                for (int i = side; i < ClassicFieldState.PlayerCount; i += 2)
                {
                    int h = humans.HumanOf(i);
                    if (h != 0 && !humans.IsBotPad(h)) return i;
                }
            return side;
        }

        // Use the shootout's first kicker, defending keeper and ball (00:BDFA), mirrored for the left goal.
        private static void PlacePenalty(Span<byte> ram, ClassicPrgRom rom)
        {
            int kicker = PenaltyKicker(ram, ClassicStepState.Current?.Humans);
            int defending = (kicker & 1) ^ 1;
            Place(ram, rom, kicker, 0, defending);
            Place(ram, rom, 10 + defending, 5, defending);
            Place(ram, rom, ClassicFieldState.BallIndex, 6, defending);
        }

        private static void Place(Span<byte> ram, ClassicPrgRom rom, int obj, int row, int defending)
        {
            int at = 0xBDFA + 4 * row;
            int offset = Bank00(rom, at) | Bank00(rom, at + 1) << 8;
            int x = defending == 0 ? 0x200 - offset : 0x200 + offset;
            var slot = ram.Slice(obj);
            FieldWord.X.Write(slot, x);
            FieldWord.Y.WriteLow(slot, Bank00(rom, at + 2));
            FieldWord.Y.WriteHigh(slot, Bank00(rom, at + 3));
        }

        // BD57..BDA6
        private static void Camera(Span<byte> ram, ClassicPrgRom rom, bool penalty, bool series)
        {
            var cpu = ClassicImage.From(ram);
            cpu.CameraOffset = 0x30;
            cpu.CameraTarget = 0x0C;
            int y = ((penalty ? 3 : cpu.Restart) << 2) & 0xFF; // central free-kick camera at the same end
            if ((cpu.Scratch[0x2B] & 0x01) != 0) y += 2;
            if (series) { cpu.CameraTarget = 0x4C; y = 0x10; }
            for (int x = 0; x < 2; x++, y++)
                cpu.Camera.ScrollByte(x) = cpu.Camera.ProjectionByte(x) = Bank00(rom, 0xBDA7 + (y & 0xFF));
            cpu.Camera.ScrollYLow = cpu.Camera.ProjectionYLow = 0x48;
            cpu.Camera.ScrollYHigh = cpu.Camera.ProjectionYHigh = 0;
        }

        // 05:BDB0
        internal static void Palettes(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.SpritePalette(0) = 1;
            TeamRecord? left = TeamRecord.Current(0), right = TeamRecord.Current(1);   // E7.n
            cpu.SpritePalette(1) = left?.Palette0 ?? Bank05(rom, 0xBDD6 + (new ClassicTeamState(ram, 0).EngineTeam << 1));
            int y = new ClassicTeamState(ram, 1).EngineTeam << 1;
            cpu.SpritePalette(2) = right?.Palette0 ?? Bank05(rom, 0xBDD6 + y);
            cpu.SpritePalette(3) = right?.Palette1 ?? Bank05(rom, 0xBDD7 + y);
        }

        // 05:BD38
        internal static void Faces(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var left = new ClassicTeamState(ram, 0);
            var right = new ClassicTeamState(ram, 1);
            cpu.Scratch[0x1C] = 0;
            cpu.Scratch[0x1D] = 1;
            bool swap = (right.EngineTeam & 0x03) == 0;
            if (swap) { cpu.Scratch[0x1C] = 1; cpu.Scratch[0x1D] = 0; }
            cpu.SpriteBank(1) = Bank05(rom, 0xBDF7 + ((swap ? left : right).EngineTeam << 1));
            cpu.SpriteBank(2) = Bank05(rom, 0xBDF6 + ((swap ? right : left).EngineTeam << 1));
            int y = (cpu.Scratch[0x1C] << 1) & 0xFF;
            if ((left.EngineTeam & 0x03) == 0) y = 4;
            cpu.Scratch[0x2C] = Bank05(rom, 0xBE16 + y);
            cpu.Scratch[0x2D] = Bank05(rom, 0xBE17 + y);
            y = (cpu.Scratch[0x1D] << 1) & 0xFF;
            if ((right.EngineTeam & 0x03) == 0) y = 4;
            cpu.Scratch[0x2E] = Bank05(rom, 0xBE16 + y);
            cpu.Scratch[0x2F] = Bank05(rom, 0xBE17 + y);
            int a = cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8, b = cpu.Scratch[0x2E] | cpu.Scratch[0x2F] << 8;
            for (int position = 0; position < TeamLineup.Positions; position++)
            {
                cpu.Slot(2 * position).Face = Read(ram, rom, a + left.RosterIndex(position), 5);
                cpu.Slot(1 + 2 * position).Face = Read(ram, rom, b + right.RosterIndex(position), 5);
            }
        }

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address, int bank = 0)
        {
            var cpu = ClassicImage.From(ram);
            address &= 0xFFFF;
            if (address < 0x2000) return cpu.Mirrored(address);
            if (address >= 0x8000 && address < 0xC000) return rom.ReadByte(ClassicRomAddress.Source(bank, (ushort)address));
            if (address >= 0xC000) return rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
            throw new NotSupportedException($"Read of ${address:X4} (PPU/APU/PRG-RAM) is not modelled.");
        }

        private static byte Bank00(ClassicPrgRom rom, int address) => Read(default, rom, address, 0);
        private static byte Bank05(ClassicPrgRom rom, int address) => Read(default, rom, address, 5);
    }
}
