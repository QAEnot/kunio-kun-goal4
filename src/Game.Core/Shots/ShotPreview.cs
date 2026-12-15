using System;
using System.Collections.Generic;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Core.Shots
{
    /// <summary>One frame of a previewed shot: ball position (field units), super id and subtype of the running link; E27.c: the ball's
    /// animation byte <c>$80</c> (frame, bit 7 = not mirrored) as the super's script set it, its sprite set <c>$6D</c> and the sprite CHR
    /// bank <c>$05BB</c> the match selects for that frame (far $16, <see cref="ClassicSpriteBanks"/>).</summary>
    public readonly struct ShotFrame
    {
        public ShotFrame(int x, int y, int z, byte super, byte subtype) : this(x, y, z, super, subtype, 0, 0, 0) { }

        public ShotFrame(int x, int y, int z, byte super, byte subtype, byte animation, byte spriteSet, byte bank)
        {
            X = x; Y = y; Z = z; Super = super; Subtype = subtype; Animation = animation; SpriteSet = spriteSet; Bank = bank;
        }

        public int X { get; }
        public int Y { get; }
        public int Z { get; }
        public byte Super { get; }
        public byte Subtype { get; }
        public byte Animation { get; }
        public byte SpriteSet { get; }
        public byte Bank { get; }
    }

    /// <summary>How a previewed shot ended.</summary>
    public enum ShotEnd : byte
    {
        /// <summary>The chain ended and the ball dropped to an ordinary bounce (movement 06).</summary>
        Landed,

        /// <summary>The ball crossed the goal line (no keeper in the preview).</summary>
        Goal,

        /// <summary>The ball dropped behind a goal line: over the bar or wide.</summary>
        Missed,

        /// <summary>The ball left the shot handler another way.</summary>
        Left,

        /// <summary>The frame limit was reached while the shot still ran.</summary>
        Limit,
    }

    /// <summary>
    /// E27.d: one link of a super chain as the shot handler reads it (research/notes/SHOT_DATA.md §1): the next link (0 = end, bit 7 = wait
    /// for the ball to touch down or the timer) and the subtype (04:BD68/BD69, T358's 08:$8400 where it differs), and the subtype's planar
    /// speed scale (0 = keep), vertical speed $042E (04:BD4A/BD4B) and timer (04:BD5E; $80 and above = from the distance to the goal line).
    /// </summary>
    public readonly struct SuperLink
    {
        public SuperLink(byte id, byte next, byte subtype, byte scale, byte verticalSpeed, byte timer)
        {
            Id = id; Next = next; Subtype = subtype; Scale = scale; VerticalSpeed = verticalSpeed; Timer = timer;
        }

        public byte Id { get; }
        public byte Next { get; }
        public byte Subtype { get; }
        public byte Scale { get; }
        public byte VerticalSpeed { get; }
        public byte Timer { get; }
        public bool WaitsTouchdown => Next >= 0x80;
        public bool DistanceTimer => Timer >= 0x80;
    }

    /// <summary>A previewed shot: the ball's frames, the chain of super ids it passed and how it ended.</summary>
    public sealed class ShotPath
    {
        public ShotPath(byte super, IReadOnlyList<ShotFrame> frames, IReadOnlyList<byte> chain, ShotEnd end)
        {
            Super = super; Frames = frames; Chain = chain; End = end;
        }

        public byte Super { get; }
        public IReadOnlyList<ShotFrame> Frames { get; }
        public IReadOnlyList<byte> Chain { get; }
        public ShotEnd End { get; }
    }

    /// <summary>
    /// E7.q: runs a super in Core (SHOT_DATA.md §4): a scratch match RAM with object 2 owning the ball at the kick point,
    /// <c>$050F</c> = the super, then ball movement 05 (<see cref="ClassicShot.RunHandler"/>) and the field bounds (06:B8C5)
    /// each frame. No other objects take part (they stand in the far corner), so the path is the super's own.
    /// The chooser (04:BA1B) is skipped: the super is given, not picked by zone and height.
    /// </summary>
    public static class ShotPreview
    {
        public const int Ball = 12, Owner = 2;

        /// <summary>A kick from the middle of the field towards the right goal, as the editor shows it.</summary>
        /// <summary>The goal lines' X where the preview's goals were scored (right; left mirrored as 06:BA31 does).</summary>
        public const int GoalRight = 0x376, GoalLeft = 0x400 - GoalRight - 1;

        public const int KickX = 0x200, KickY = 0x0B0, KickZ = 0x10;

        /// <summary>The super ids of a rule: the original's chain table ends at $2B (04:BDC0); T358 adds $2C, $2E-$30.</summary>
        public static bool IsSuper(ShotRule rule, int id) =>
            id >= 0 && (rule == ShotRule.Hack ? id <= 0x30 && id != 0x2D : id <= 0x2B);

        /// <summary>E27.d: link <paramref name="id"/> of <paramref name="rule"/>'s chain table with its subtype's physics and timer.</summary>
        public static SuperLink Link(ClassicPrgRom rom, ShotRule rule, int id)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (id < 0 || id > 0x7F) throw new ArgumentOutOfRangeException(nameof(id));
            byte B4(int address) => rom.ReadByte(ClassicRomAddress.Source(4, (ushort)address));
            if (!(rule == ShotRule.Hack && T358Supers.Link(id, out byte next, out byte subtype)))
            {
                next = B4(0xBD68 + ((id << 1) & 0xFF));
                subtype = B4(0xBD69 + ((id << 1) & 0xFF));
            }
            int y = (subtype << 1) & 0xFF;
            return new SuperLink((byte)id, next, subtype, B4(0xBD4A + y), B4(0xBD4B + y), B4(0xBD5E + subtype));
        }

        /// <summary>E27.f: link <paramref name="id"/> as Core reads it with the custom supers of <paramref name="customs"/>.</summary>
        public static SuperLink Link(ClassicPrgRom rom, ShotRule rule, int id, SuperTable? customs)
        {
            if (customs?.Get(id) is { } row)
                return new SuperLink((byte)id, row.Next, row.Subtype, row.Speed, row.Lift, row.Timer);
            return Link(rom, rule, id);
        }

        /// <summary>E27.f: a custom super (a draft of the editor) run as Core runs it in a match: its first phase gets id $31.</summary>
        public static ShotPath Run(ClassicPrgRom rom, ShotRule rule, CustomSuper super, int kickX = KickX, int kickY = KickY,
            int kickZ = KickZ, bool facingLeft = false, int frameLimit = 400)
        {
            if (super is null) throw new ArgumentNullException(nameof(super));
            var table = new SuperTable(new[] { super });
            return Run(rom, rule, (byte)table.IdOf(super.Key), kickX, kickY, kickZ, facingLeft, frameLimit, table);
        }

        public static ShotPath Run(ClassicPrgRom rom, ShotRule rule, byte superId, int kickX = KickX, int kickY = KickY,
            int kickZ = KickZ, bool facingLeft = false, int frameLimit = 400, SuperTable? customs = null)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (!IsSuper(rule, superId) && !(customs?.IsCustom(superId) ?? false))
                throw new ArgumentOutOfRangeException(nameof(superId), "Not a super of this rule.");
            var ram = new byte[ClassicMatch.StateSize];
            for (int o = 0; o < 12; o++)
            {
                ram[0x314 + o] = 0x10; ram[0x34D + o] = 0x10;                       // far corner, out of the ball's way
                ram[0x650 + o] = 0x80;                                               // computer: no steering by pads
            }
            ram[0x4D6] = Owner;
            ram[0x459 + Owner] = 0x89;
            ram[0x4A3 + Owner] = facingLeft ? (byte)0x80 : (byte)0;
            ram[0x4B0 + Owner] = 0xFF;
            ram[0x532 + Owner] = 1;
            ram[0x4A3 + Ball] = ram[0x4A3 + Owner];
            ram[0x4B0 + Ball] = 0xFF;
            ram[0x314 + Ball] = (byte)kickX; ram[0x327 + Ball] = (byte)(kickX >> 8);
            ram[0x34D + Ball] = (byte)kickY; ram[0x360 + Ball] = (byte)(kickY >> 8);
            ram[0x386 + Ball] = (byte)kickZ; ram[0x399 + Ball] = (byte)(kickZ >> 8);
            ram[0x57] = 2;
            ram[0x61 + Ball] = rom.ReadByte(ClassicRomAddress.Source(0, 0xBDC9 + Ball));   // E27.c: the ball's sprite set (00:BDC9, kickoff)
            ClassicActionTransition.InitializeMovement(ram, Ball, 0x05);
            ram[0x50F] = superId; ram[0x510] = 0; ram[0x512] = 0;
            ram[0x4F0] = 0x28;
            if (superId == 0x1E) ram[0x525] = 0x7F;                                  // as the chooser (04:BA1B) does

            var frames = new List<ShotFrame>();
            var chain = new List<byte> { superId };
            ShotEnd end = ShotEnd.Limit;
            var state = new ClassicStepState { Rules = new MatchRules(new MatchConfig(team0: 0, team1: 3, shotRule: rule)), CustomSupers = customs };
            using (ClassicStepState.Enter(state))
            {
                for (int f = 0; f < frameLimit; f++)
                {
                    ClassicShot.RunHandler(ram, Ball, rom);
                    if ((ram[0x459 + Ball] & 0x7F) == 0x05) ClassicBallBounds.Run(ram, Ball, rom);
                    byte super = (byte)(ram[0x50F] & 0x7F);
                    if (super != chain[chain.Count - 1] && ram[0x510] != 0) chain.Add(super);
                    ClassicSpriteBanks.SelectBallBank(ram, rom);                     // E27.c: the ball's CHR bank (presentation byte $05BB)
                    frames.Add(new ShotFrame(ram[0x314 + Ball] | ram[0x327 + Ball] << 8, ram[0x34D + Ball] | ram[0x360 + Ball] << 8,
                        (short)(ram[0x386 + Ball] | ram[0x399 + Ball] << 8), super, ram[0x510], ram[0x74 + Ball], ram[0x61 + Ball], ram[0x5BB]));
                    if ((ram[0x52A] | ram[0x52B]) != 0) { end = ShotEnd.Goal; break; }
                    byte movement = (byte)(ram[0x459 + Ball] & 0x7F);
                    if (movement == 0x06) { end = ShotEnd.Landed; break; }
                    if (movement != 0x05) { end = ShotEnd.Left; break; }
                }
            }
            if (end == ShotEnd.Landed && frames.Count > 0 && (frames[frames.Count - 1].X > GoalRight || frames[frames.Count - 1].X < GoalLeft))
                end = ShotEnd.Missed;
            return new ShotPath(superId, frames, chain, end);
        }
    }
}
