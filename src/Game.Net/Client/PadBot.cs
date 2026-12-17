using System;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Simulation;

namespace Kunio.Game.Net.Client
{
    /// <summary>
    /// E31.d: a simple pad AI for one human number of a network client (the netplay debug mode's bots, E31): each call gives the NES pad
    /// byte (A $80, B $40, Up $08, Down $04, Left $02, Right $01; never Start $10 or Select $20) for that human from the client's own
    /// present predicted match (<see cref="RollbackSession.Match"/>), so its inputs go through the network like a person's. Debug only:
    /// no claim of faithfulness to the NES AI.
    /// <list type="bullet">
    /// <item>The controlled object: <see cref="ClassicNetMatch.PositionOf"/> (an extended line-up, <see cref="HumanControl"/>), else the
    /// object of the human's pad (<see cref="ClassicNetMatch.PadHumans"/>, `$0568+pad`).</item>
    /// <item>Play: with the ball it dribbles to the opponents' goal (side 0 attacks high X: goal lines X $70/$390, posts Y $95..$F3, as
    /// <c>BotKeepers</c>/<c>BotTactics</c> read them) and shoots (B) in range, sometimes passes (A); without the ball it runs to the
    /// ball, except on defence far from the ball when the ball is in its own half: then it falls back between the ball and its goal; a
    /// teammate's carry is supported a little ahead of the ball; an opponent's carry next to it is tackled (B) now and then. A keeper
    /// stays on its goal line unless the ball comes near.</item>
    /// <item>Kickoff (`$5C` bit 0, which waits for the owner's human to press A or B, 04:B850): the owner's bot passes (A) after a short
    /// seeded wait; everybody else presses nothing. A shootout (`$57` bit 5): the kicker shoots (B) after a wait. Pause, goal and
    /// half-time sub-screens (`$59` ≠ 1, 2): nothing (the half settings go by commands, not pads).</item>
    /// <item>Buttons are pressed for <see cref="PressFrames"/> frames and released for at least as long, so the game's edge rule (press
    /// = raw &amp; ~previous hold, 07:EDCD) sees each press. Time is the frame counter `$0300` (one per step): the bot's clock and
    /// random advance only when it changes, so calling it several times a step (a Godot frame faster than the step) changes nothing.</item>
    /// </list>
    /// RAM addresses are the ones Game.Core already reads with the same meaning (E9's typed state is not built): positions
    /// `$0314/$0327` (X), `$034D/$0360` (Y) of objects 0-$0B and the ball $0C; ball owner `$04D6`, owned `$0492` bit 6; sub-screen `$59`;
    /// field state `$5C`; mode `$57`.
    /// </summary>
    public sealed class PadBot
    {
        public const byte A = 0x80, B = 0x40, Up = 0x08, Down = 0x04, Left = 0x02, Right = 0x01;

        /// <summary>Frames a button is held (and at least released) per press.</summary>
        public const int PressFrames = 4;

        /// <summary>Distance to the goal line (pixels) from which a carrier shoots.</summary>
        public const int ShotRange = 0x70;

        private const int Ball = 0x0C, FirstKeeper = 0x0A;
        private const int LowGoalX = 0x70, HighGoalX = 0x390, GoalMidY = 0xC4, PostTop = 0x95, PostBottom = 0xF3;
        private const int HalfDepth = 0x190, FarFromBall = 0x60, DeadZone = 6;

        private readonly Random _random;
        private int _frame = -1;
        private byte _held;                                 // the button now held (A or B, 0 none)
        private int _heldLeft, _restLeft, _wait = -1;
        private int _wobble;                                // a small seeded Y offset, changed now and then
        private int _roll;                                  // this frame's random draw (0-599), so extra calls in a frame change nothing

        public PadBot(int seed) => _random = new Random(seed);

        /// <summary>The pad of <paramref name="client"/>'s own human from its present predicted match; 0 outside a match, for a spectator
        /// or when the session's match is not a <see cref="ClassicNetMatch"/> (the Godot client wraps it in a TappedNetMatch: pass its
        /// <c>Inner</c> to <see cref="Pad(INetMatch, int)"/> then).</summary>
        public byte Pad(NetClient client)
        {
            MatchClient? match = client?.Match;
            return match == null ? (byte)0 : Pad(match.Session.Match, match.Session.Human);
        }

        /// <summary>The pad of <paramref name="human"/> (1-12) in <paramref name="match"/> (a <see cref="ClassicNetMatch"/>; others give
        /// 0).</summary>
        public byte Pad(INetMatch match, int human) => match is ClassicNetMatch classic ? Pad(classic, human) : (byte)0;

        /// <summary>The pad of <paramref name="human"/> (1-12) in <paramref name="match"/>; 0 when the human drives nothing.</summary>
        public byte Pad(ClassicNetMatch match, int human)
        {
            if (match is null) throw new ArgumentNullException(nameof(match));
            int obj = ControlledObject(match, human);
            return obj < 0 ? (byte)0 : Pad(match.Match.Ram, obj);
        }

        /// <summary>The object (0-$0B) <paramref name="human"/> drives now, -1 for none.</summary>
        public static int ControlledObject(ClassicNetMatch match, int human)
        {
            if (match is null) throw new ArgumentNullException(nameof(match));
            if (human < 1 || human > HumanControl.Humans) return -1;
            if (match.Match.Humans != null) return match.PositionOf(human);
            ReadOnlySpan<byte> pads = match.PadHumans, ram = match.Match.Ram;
            for (int pad = 0; pad < pads.Length; pad++)
                if (pads[pad] == human) return ram[0x568 + pad] <= HumanControl.LastObject ? ram[0x568 + pad] : -1;
            return -1;
        }

        /// <summary>The pad of the human driving object <paramref name="obj"/> (0-$0B) in the match RAM <paramref name="ram"/>.</summary>
        public byte Pad(ReadOnlySpan<byte> ram, int obj)
        {
            if (ram.Length < ClassicMatch.StateSize) throw new ArgumentException("The 2 KiB match RAM expected.", nameof(ram));
            if (obj < 0 || obj > HumanControl.LastObject) return 0;
            if (ram[0x300] != _frame)
            {
                _frame = ram[0x300];
                Tick();
            }

            int side = obj & 1;
            bool owned = (ram[0x492] & 0x40) != 0;
            int owner = ram[0x4D6];
            bool mine = owned && owner == obj;

            if ((ram[0x5C] & 0x01) != 0 || (ram[0x57] & 0x20) != 0)
            {
                // Kickoff or shootout: only the ball's owner acts, with one button after a wait; no direction.
                if (!mine) { _wait = -1; return Buttons(); }
                if (_wait < 0) _wait = 20 + _roll % 40;
                if (_wait == 0) Press((ram[0x57] & 0x20) != 0 ? B : A);
                return Buttons();
            }

            if (ram[0x59] != 2 || (ram[0x5C] & 0x80) != 0) { _wait = -1; return Buttons(); }   // not play, or paused

            int x = X(ram, obj), y = Y(ram, obj), bx = X(ram, Ball), by = Y(ram, Ball);
            int goalX = side == 0 ? HighGoalX : LowGoalX, ownGoalX = side == 0 ? LowGoalX : HighGoalX;
            int forward = side == 0 ? 1 : -1;
            int tx, ty;
            if (mine)
            {
                tx = goalX;
                ty = GoalMidY + _wobble;
                if (Math.Abs(goalX - x) <= ShotRange && y >= PostTop - 0x20 && y <= PostBottom + 0x20) Press(B);
                else if (_roll < 4) Press(A);                                       // 1 in 150 frames
            }
            else if (obj >= FirstKeeper)
            {
                bool near = Distance(x, y, bx, by) < 0x40 && Math.Abs(bx - ownGoalX) < 0xA0;
                tx = near ? bx : ownGoalX + forward * 0x18;
                ty = near ? by : Clamp(by, PostTop, PostBottom);
            }
            else if (owned && (owner & 1) == side)
            {
                tx = bx + forward * 0x40;                                           // a teammate carries: run a little ahead
                ty = by + (y < by ? -0x30 : 0x30) + _wobble;
            }
            else
            {
                bool defence = Math.Abs(bx - ownGoalX) < HalfDepth;
                if (owned && defence && Distance(x, y, bx, by) > FarFromBall)
                {
                    tx = (bx + ownGoalX) / 2;                                       // fall back between the ball and the own goal
                    ty = (by + GoalMidY) / 2;
                }
                else
                {
                    tx = bx;
                    ty = by;
                    if (owned && Distance(x, y, bx, by) < 0x10 && _roll < 50) Press(B);   // tackle the carrier, 1 in 12
                }
            }

            byte pad = Buttons();
            if (tx > x + DeadZone) pad |= Right;
            else if (tx < x - DeadZone) pad |= Left;
            if (ty > y + DeadZone) pad |= Down;
            else if (ty < y - DeadZone) pad |= Up;
            return pad;
        }

        // One frame of the bot's clock: the held button runs out, then the rest after it; the kickoff wait; the wobble.
        private void Tick()
        {
            if (_heldLeft > 0 && --_heldLeft == 0)
            {
                _held = 0;
                _restLeft = PressFrames;
            }
            else if (_heldLeft == 0 && _restLeft > 0) _restLeft--;
            if (_wait > 0) _wait--;
            _roll = _random.Next(600);
            if (_roll >= 590) _wobble = _random.Next(-0x18, 0x19);
        }

        private void Press(byte button)
        {
            if (_held != 0 || _restLeft > 0) return;
            _held = button;
            _heldLeft = PressFrames;
            _wait = -1;
        }

        private byte Buttons() => _held;

        private static int X(ReadOnlySpan<byte> ram, int o) => ram[0x314 + o] | ram[0x327 + o] << 8;

        private static int Y(ReadOnlySpan<byte> ram, int o) => ram[0x34D + o] | ram[0x360 + o] << 8;

        private static int Distance(int x0, int y0, int x1, int y1) => Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));

        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
