using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>The super shot rules of a match with <see cref="MatchRules"/> (E23; developer, 2026-12-09: a game setting, default Hack).</summary>
    public enum ShotRule : byte
    {
        /// <summary>The original's super shots (04:BA1B..BE0B).</summary>
        Original = 0,

        /// <summary>The T358 hack's super shots (<see cref="T358Supers"/>).</summary>
        Hack = 1,
    }

    /// <summary>
    /// E23.b: the super shots of the T358 hack (research/notes/T358-SUPERS.md), hooked into <see cref="ClassicShot"/> while the match's
    /// <see cref="MatchRules.ShotRule"/> is <see cref="ShotRule.Hack"/>. The hack keeps the original's shot code; it changes:
    /// <list type="bullet">
    /// <item>the zones of the chooser (`$BB0E`): $01FF, $0290, $0390 instead of $0160, $0290, $0350;</item>
    /// <item>the high-shot threshold of a human at difficulty 2 (`$BDD7`+2): $20 instead of $24;</item>
    /// <item>the chain table (08:`$8400`): $08 -> $2E, $11 -> $2F, $12 -> $2C, $23 ends, new links $2C, $2E, $2F, $30;</item>
    /// <item>the aerial catch window (12:`$8EA0`, `$0725/$0726`): a ball caught in the air is no super for about 12 frames;</item>
    /// <item>the forced facing of the one-touch shot out of the $5B skill jump (`$6730`, `$6750`, `$0776`).</item>
    /// </list>
    /// The hack's per-character table (`$BE20/$BEF0`) gives the original's supers and powers for every character, so the original's
    /// lookup stays. The hack's RAM bytes `$0725`, `$0726` and `$0776` are the original's sound driver RAM ($0700-$07FF), so the state
    /// is kept here and goes into the match's snapshot (<see cref="Size"/> bytes). The hack's `$0777/$0778` (no effect seen on the
    /// machine) are not taken.
    /// </summary>
    public sealed class T358Supers
    {
        /// <summary>Bytes of <see cref="Save"/>: `$0725` (window), `$0726` (its owner), `$0776` (forced facing).</summary>
        public const int Size = 3;
        private const int Ball = 12;

        /// <summary>`$0725`: frames left of the aerial catch window (0: closed).</summary>
        public byte Window { get; private set; }

        /// <summary>`$0726`: the owner the window was opened for.</summary>
        public byte WindowOwner { get; private set; }

        /// <summary>`$0776`: the next chooser takes the side's facing.</summary>
        public bool ForcedFacing { get; private set; }

        /// <summary>Anything differs from <see cref="Clear"/> (the snapshot hash takes the bytes then).</summary>
        public bool Active => Window != 0 || WindowOwner != 0 || ForcedFacing;

        public void Save(Span<byte> bytes)
        {
            if (bytes.Length < Size) throw new ArgumentException($"{Size} bytes.", nameof(bytes));
            bytes[0] = Window;
            bytes[1] = WindowOwner;
            bytes[2] = ForcedFacing ? (byte)1 : (byte)0;
        }

        /// <summary>Reads <see cref="Save"/>'s bytes; throws <see cref="ArgumentException"/> for bytes it cannot produce.</summary>
        public void Load(ReadOnlySpan<byte> bytes)
        {
            if (bytes.Length < Size) throw new ArgumentException($"{Size} bytes.", nameof(bytes));
            if (bytes[0] > 0x0C || bytes[1] > Ball || bytes[2] > 1) throw new ArgumentException("Unknown super shot state.", nameof(bytes));
            Window = bytes[0];
            WindowOwner = bytes[1];
            ForcedFacing = bytes[2] != 0;
        }

        /// <summary>The state of a new match.</summary>
        public void Clear()
        {
            Window = WindowOwner = 0;
            ForcedFacing = false;
        }

        /// <summary>Lower bounds of zones 2, 4 and 6 (field X towards the attacked goal).</summary>
        internal static int Zone(int index) => index switch { 0 => 0x01FF, 1 => 0x0290, _ => 0x0390 };

        /// <summary>`$BDD7` with the hack's change at index 2.</summary>
        internal static byte HighThreshold(int index, byte original) => index == 2 ? (byte)0x20 : original;

        /// <summary>08:`$8400` where it differs from the original's 04:`$BD68`: (next, subtype) of super <paramref name="super"/>.</summary>
        internal static bool Link(int super, out byte next, out byte subtype)
        {
            (next, subtype) = super switch
            {
                0x08 => ((byte)0x2E, (byte)0x05),
                0x11 => ((byte)0x2F, (byte)0x07),
                0x12 => ((byte)0x2C, (byte)0x01),
                0x23 => ((byte)0x00, (byte)0x04),
                0x2C => ((byte)0xFF, (byte)0x03),
                0x2E => ((byte)0x00, (byte)0x04),
                0x2F => ((byte)0xB0, (byte)0x01),
                0x30 => ((byte)0xFF, (byte)0x03),
                _ => ((byte)0xFF, (byte)0xFF),
            };
            if (subtype != 0xFF) return true;
            next = subtype = 0;
            return false;
        }

        // 1C:8300 -> $1F. These two scripts change when $FF calls $BCE3. Both
        // use one tick per frame. The other four finite scripts retain their durations.
        internal static int ChangedDuration(int id) => id switch { 0x08 => 30, 0x15 => 6, _ => 0 };

        // The original CHR fallback loops two frames ($08) or ends after four ($15).
        internal static int FallbackFrame(int id, int tick) => id == 0x08 ? tick & 1 : tick < 4 ? tick : 3;

        /// <summary>
        /// The original's shot script shown for a super the original does not have: the link it replaces ($2E for $04, $2F for $12,
        /// $2C and $30 for $13). The renderer uses the independent T358 scripts (1C:$8300).
        /// </summary>
        internal static byte Script(byte super)
        {
            int replaced = (super & 0x7F) switch { 0x2E => 0x04, 0x2F => 0x12, 0x2C => 0x13, 0x30 => 0x13, _ => -1 };
            return replaced < 0 ? super : (byte)(super & 0x80 | replaced);
        }

        /// <summary>
        /// 12:`$8EA0`, once a field frame before the objects (the hack's list 12:`$8022`), not while `$5C` != 0: the window counts down;
        /// for its first 2 frames the owner keeps the ball in the air (`$0486` = $D8, the side's `$052A` bit 7) or a new owner ends it.
        /// It opens while the ball is held by its owner (movement $91) who is in the air with it (`$0486` $D0 or $D8).
        /// </summary>
        internal void Tick(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.MatchFlags != 0) return;
            if (Window != 0)
            {
                if (--Window == 0 || Window < 0x0A) return;
                int held = WindowOwner;
                if (held == cpu.LastOwner) { Hold(ram, held); return; }
                Window = 0;
            }

            if (cpu.Slot(Ball).Movement != 0x91) return;
            int owner = cpu.LastOwner;
            if (owner > Ball) return;
            WindowOwner = (byte)owner;
            if (cpu.Slot(owner).StateFlags != 0xD0 && cpu.Slot(owner).StateFlags != 0xD8) return;
            Window = 0x0C;
            Hold(ram, owner);
        }

        private static void Hold(Span<byte> ram, int owner)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(owner).StateFlags = 0xD8;
            int side = owner & 1;
            cpu.Team(side).SideFlags = (byte)(cpu.Team(side).SideFlags & 1 | 0x80);
        }

        /// <summary>`$7167` in the chooser after the zone: the window's owner shoots: zone 0 (no super), the window closes.</summary>
        internal void CloseWindow(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            if (Window == 0 || cpu.LastOwner != WindowOwner) return;
            Window = 0;
            cpu.Scratch[0x1C] = 0;
        }

        /// <summary>`$6730` at 06:AD86 (ball movement 5 from a touch, after the owner is set): the owner in the $5B skill jump.</summary>
        internal void OneTouch(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            int owner = cpu.LastOwner;
            if ((cpu.Slot(owner).Movement & 0x7F) == 0x5B) ForcedFacing = true;
        }

        /// <summary>`$6750`, the chooser's facing: the owner's, or once after <see cref="OneTouch"/> the side's ($00 side 0, $80 side 1;
        /// side 0 when `$57` is $22 or $62).</summary>
        internal byte Facing(Span<byte> ram, int owner)
        {
            var cpu = ClassicImage.From(ram);
            if (!ForcedFacing) return cpu.Slot(owner).Facing;
            ForcedFacing = false;
            int side = cpu.Mode == 0x22 || cpu.Mode == 0x62 ? 0 : owner & 1;
            return side == 0 ? (byte)0x00 : (byte)0x80;
        }
    }
}
