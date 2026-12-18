using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>The character skill rules of a match with <see cref="MatchRules"/> (E32; developer, 2026-12-18: a game setting, default Hack).</summary>
    public enum SkillRule : byte
    {
        /// <summary>The original's skill check (06:A03F) and its routes.</summary>
        Original = 0,

        /// <summary>The T358 hack's skills (<see cref="T358Skills"/>).</summary>
        Hack = 1,
    }

    /// <summary>
    /// E32.c: the character skills of the T358 hack (research/notes/T358-SKILLS.md, "T358 patches" T1-T5), hooked into
    /// <see cref="ClassicAirMovement.Skill"/>, <see cref="ClassicPadRouter"/> and <see cref="ClassicTeamStats"/> while the match's
    /// <see cref="MatchRules.SkillRule"/> is <see cref="SkillRule.Hack"/>. The hack changes:
    /// <list type="bullet">
    /// <item>0D:`$A03F`: Y = 2 (jump volley) dispatches without the roster bit $20 and without the wind; its handler `$A09B` needs
    /// `$0740+X`, clears it, then $32 -> $48, $34 -> $4C;</item>
    /// <item>`$0740+X` is written only by the human pad router (09:`$BD45`, the hook of 04:B721): wind 0 only Sadzhi (team type 0, roster 2),
    /// wind 1 a runner, wind 2 anyone; left or right alone towards the own goal (`$6710`), in the air;</item>
    /// <item>Y = 4 (drill) keeps only $31 -> $4A and $42 -> $4E; Y = 3 (spinner) sets `$0785` = 1, counted down every frame (12:`$89A0`);</item>
    /// <item>Y = 6 (krutyshka): the owner condition is gone, vertical launch 1 (06:9B60) before $5B;</item>
    /// <item>the loader never sets the lightning protection bit $01 from the condition (T5).</item>
    /// </list>
    /// `$0740..$074B` and `$0785` are the original's sound driver RAM, so the state is kept here and goes into the match's snapshot
    /// (<see cref="Size"/> bytes).
    /// </summary>
    public sealed class T358Skills
    {
        /// <summary>Bytes of <see cref="Save"/>: the `$0740+X` flags of objects 0..11 (bit X, little endian), `$0785`.</summary>
        public const int Size = 3;
        private const int Objects = 12;

        private int _volley;

        /// <summary>`$0785`: the keeper's ball contact is skipped while not 0 (T3).</summary>
        public byte Spinner { get; internal set; }

        /// <summary>Anything differs from <see cref="Clear"/> (the snapshot hash takes the bytes then).</summary>
        public bool Active => _volley != 0 || Spinner != 0;

        /// <summary>`$0740+X`: the next jump volley check of object <paramref name="x"/> passes.</summary>
        public bool Volley(int x) => (uint)x < Objects && (_volley >> x & 1) != 0;

        internal void SetVolley(int x, bool on)
        {
            if ((uint)x >= Objects) throw new ArgumentOutOfRangeException(nameof(x));
            _volley = on ? _volley | 1 << x : _volley & ~(1 << x);
        }

        public void Save(Span<byte> bytes)
        {
            if (bytes.Length < Size) throw new ArgumentException($"{Size} bytes.", nameof(bytes));
            bytes[0] = (byte)_volley;
            bytes[1] = (byte)(_volley >> 8);
            bytes[2] = Spinner;
        }

        /// <summary>Reads <see cref="Save"/>'s bytes; throws <see cref="ArgumentException"/> for bytes it cannot produce.</summary>
        public void Load(ReadOnlySpan<byte> bytes)
        {
            if (bytes.Length < Size) throw new ArgumentException($"{Size} bytes.", nameof(bytes));
            if (bytes[1] > 0x0F || bytes[2] > 1) throw new ArgumentException("Unknown skill state.", nameof(bytes));
            _volley = bytes[0] | bytes[1] << 8;
            Spinner = bytes[2];
        }

        /// <summary>The state of a new match.</summary>
        public void Clear()
        {
            _volley = 0;
            Spinner = 0;
        }

        /// <summary>12:`$89A0`, every field frame before the objects (the hack's list 12:`$8001`): `$0785` counts down to 0.</summary>
        internal void Tick()
        {
            if (Spinner != 0) Spinner--;
        }

        /// <summary>
        /// 09:`$BD45`, after the router stored rule action `$0479+X` (pad bits in `$1D`): for actions $32-$35, $42 and $3B the jump volley
        /// flag is set (the action becoming $34 for $42/$35, else $32) or cleared; other actions leave it.
        /// </summary>
        internal void Gate(Span<byte> ram, int x)
        {
            int action = ram[0x479 + x];
            if (!(action >= 0x32 && action < 0x36 || action == 0x42 || action == 0x3B)) return;
            SetVolley(x, Pass(ram, x));
        }

        private static bool Pass(Span<byte> ram, int x)
        {
            int wind = ram[0x5FC];
            if (wind == 0)
            {
                if (ram[0x52C + (x & 1)] != 0 || ram[0x532 + x] != 2) return false;   // $BDA5: Sadzhi, hard-coded
            }
            else if (wind == 1 && (ram[0x486 + x] & 0x08) == 0) return false;           // $BD62: a runner
            int pad = ram[0x1D] & 0x0F;                                                   // $BD6B
            if (pad == 0 || pad >= 3) return false;
            if ((Direction(ram, x) & 1) != 0) return false;                               // $BD77
            if (ram[0x486 + x] < 0x80) return false;                                      // $BD7E: in the air
            int action = ram[0x479 + x];
            ram[0x479 + x] = action == 0x42 || action == 0x35 ? (byte)0x34 : (byte)0x32; // $BD83 ($3B: BEQ to $32)
            return true;
        }

        /// <summary>04:B77D, the loose-ball rules of a player on the ground (context 0, class 0); T358 changed its entry $0B
        /// (landing, movement $02) from $31 to $07 and turns its entry 8 ($07, B with up/down) into the drill $31 (08:`$8820`).</summary>
        internal const int LooseBallRules = 0xB77D;

        /// <summary>3D:`$7400` after the landing rule $0B: the keeper's $41 needs left or right alone (none: $22, up/down: $28).</summary>
        internal static int LandingRule(ReadOnlySpan<byte> ram, int action)
        {
            if (action != 0x41) return action;
            int pad = ram[0x1D] & 0x0F;
            return pad == 0 ? 0x22 : pad < 3 ? 0x41 : 0x28;
        }

        /// <summary>The hitbox 3D:`$73F8` (bytes 0C 0C 0A 20 00) that `$7390` puts in `$2E` or `$30` for a spinning keeper.</summary>
        internal const int SpinnerHitbox = 0x73F8;

        private static readonly byte[] SpinnerBox = { 0x0C, 0x0C, 0x0A, 0x20, 0x00 };

        /// <summary>A byte of <see cref="SpinnerHitbox"/>; false for other addresses.</summary>
        internal static bool HitboxByte(int address, out byte value)
        {
            int i = address - SpinnerHitbox;
            value = (uint)i < SpinnerBox.Length ? SpinnerBox[i] : (byte)0;
            return (uint)i < SpinnerBox.Length;
        }

        /// <summary>
        /// 3D:`$7390`, called by the hack's ball contact 06:B3B6 after the on-screen test (X = `$43`, Y = `$44`): the first keeper
        /// ($0A/$0B, `$44` then `$43`) decides. In $5C with `$0785` != 0 the contact is skipped (false); else, when its facing `$04A3`
        /// is `$73F4[side]` ($80 side 0, $00 side 1; side 1 for both while `$57` bit 5), the first hitbox pointer of `$30`, `$2E`
        /// whose low byte is $AB becomes <see cref="SpinnerHitbox"/>.
        /// </summary>
        internal bool Contact(Span<byte> ram)
        {
            for (int i = 1; i >= 0; i--)
            {
                int y = ram[0x43 + i];
                if (y != 0x0A && y != 0x0B) continue;
                if ((ram[0x459 + y] & 0x7F) != 0x5C) return true;
                if (Spinner != 0) return false;
                int side = (ram[0x57] & 0x20) != 0 ? 1 : y & 1;
                if (ram[0x4A3 + y] != (side == 0 ? 0x80 : 0x00)) return true;
                for (int zp = 0x30; zp >= 0x2E; zp -= 2)
                {
                    if (ram[zp] != 0xAB) continue;
                    ram[zp] = SpinnerHitbox & 0xFF;
                    ram[zp + 1] = SpinnerHitbox >> 8;
                    break;
                }
                return true;
            }
            return true;
        }

        /// <summary>3D:`$6710` with A = X: X EOR `$1D`, bit 0 flipped for an odd object while `$57` bit 5.</summary>
        internal static int Direction(ReadOnlySpan<byte> ram, int x)
        {
            int a = x ^ ram[0x1D];
            if ((ram[0x57] & 0x20) != 0 && (x & 1) != 0) a ^= 1;
            return a;
        }

        /// <summary>
        /// 0D:`$A09B..$A109`, the hack's skill checks after the dispatch (the caller tested the roster bit; Y = 2 dispatches always).
        /// Returns the new movement, or -1.
        /// </summary>
        internal int Check(Span<byte> ram, int x, int c, int bit, ClassicPrgRom rom)
        {
            int state = ram[0x486 + x];
            switch (bit)
            {
                case 0: return c == 0x24 ? 0x2F : -1;
                case 1: return c == 0x19 ? 0x58 : -1;
                case 2:                                                                   // $A09B
                    if (!Volley(x)) return -1;
                    SetVolley(x, false);                                                  // $A0E5
                    return c == 0x32 ? 0x48 : c == 0x34 ? 0x4C : -1;
                case 3:                                                                   // $A0B6
                    if (c != 0x41) return -1;
                    Spinner = 1;
                    return 0x5C;
                case 4:                                                                   // $A0C8
                    if ((state & 0x08) == 0) return -1;
                    return c == 0x31 ? 0x4A : c == 0x42 ? 0x4E : -1;
                case 5: return c == 0x30 && (state & 0x40) != 0 ? 0x57 : -1;
                case 6:                                                                   // $A109
                    if (c != 0x30 && c != 0x52) return -1;
                    if (((x ^ ram[0x4D6]) & 1) == 0 || (ram[0x5C] & 0x40) != 0) return -1;
                    ClassicVerticalMotion.Launch(ram, x, 1, rom);                         // JSR $9B60 with A = 1
                    return 0x5B;
            }
            return -1;
        }
    }
}
