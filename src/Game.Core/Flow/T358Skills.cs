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
    /// E32.g (developer, 2026-12-18): with the hack's skills the human pads also get an input assist for the shot from the ball, not
    /// in the ROM: the A/B partner window is <see cref="PairWindow"/> frames and an early follow-up press is held (<see cref="FollowUp"/>).
    /// </summary>
    public sealed class T358Skills
    {
        /// <summary>Bytes of <see cref="Save"/>: the `$0740+X` flags of objects 0..11 (bits 0-11, little endian),
        /// the passer standing on the ball (bits 12-15, object + 1), `$0785`, then the follow-up buffer of pads 0..3
        /// (<see cref="Pending"/>, E32.g).</summary>
        public const int Size = 3 + Pads;
        private const int Objects = ClassicFieldState.PlayerCount;
        private const int Pads = ClassicPadPoll.PadCount;

        /// <summary>E32.g: the A/B partner window of the human pads in frames (the ROM's 07:FBA9 is 2): A and B up to 4 frames apart are
        /// A+B. A lone A or B held down reaches the router 4 frames after the press instead of 2 (a shorter tap on its release).</summary>
        public const int PairWindow = 4;

        /// <summary>E32.h: the low bits of a waiting follow-up (<see cref="Pending"/>): it waits as long as the lift lasts (E32.g dropped it
        /// after 8 frames, so an A or B pressed at once after the A+B was lost; developer, 2026-12-18).</summary>
        private const int Waiting = 0x01;

        /// <summary>E32.g: the lifted ball is in reach of the follow-up while it falls at this height or lower (`$0392`, high byte 0).
        /// Machine-free measurement in Core (tasks/E32-t358-skills/g-ball-shot-window/NOTES.md): after A+B ($0E) the kick $07 meets the
        /// falling ball when it starts at heights $28..$00, the pass $0D at $1D..$00.</summary>
        internal const int ReachHeight = 0x1D;

        private int _volley;
        private int _standPass; // Object + 1, zero outside a pass from the top of the ball.
        private readonly byte[] _pending = new byte[Pads];

        /// <summary>`$0785`: the keeper's ball contact is skipped while not 0 (T3).</summary>
        public byte Spinner { get; internal set; }

        /// <summary>Anything differs from <see cref="Clear"/> (the snapshot hash takes the bytes then).</summary>
        public bool Active => _volley != 0 || _standPass != 0 || Spinner != 0 || _pending[0] != 0 || _pending[1] != 0 || _pending[2] != 0 || _pending[3] != 0;

        /// <summary>E32.g: the follow-up waiting on pad <paramref name="pad"/>: the A ($40) / B ($20) bits of `$0570` | 1; 0: none.</summary>
        public byte Pending(int pad) => (uint)pad < Pads ? _pending[pad] : (byte)0;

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
            bytes[1] = (byte)(_volley >> 8 | _standPass << 4);
            bytes[2] = Spinner;
            for (int i = 0; i < Pads; i++) bytes[3 + i] = _pending[i];
        }

        /// <summary>Reads <see cref="Save"/>'s bytes; throws <see cref="ArgumentException"/> for bytes it cannot produce.</summary>
        public void Load(ReadOnlySpan<byte> bytes)
        {
            if (bytes.Length < Size) throw new ArgumentException($"{Size} bytes.", nameof(bytes));
            if ((bytes[1] >> 4) > Objects || bytes[2] > 1) throw new ArgumentException("Unknown skill state.", nameof(bytes));
            for (int i = 0; i < Pads; i++)
            {
                int b = bytes[3 + i];
                if (b != 0 && b != (0x20 | Waiting) && b != (0x40 | Waiting) && b != (0x60 | Waiting))
                    throw new ArgumentException("Unknown skill state.", nameof(bytes));
            }
            _volley = bytes[0] | (bytes[1] & 15) << 8;
            _standPass = bytes[1] >> 4;
            Spinner = bytes[2];
            bytes.Slice(3, Pads).CopyTo(_pending);
        }

        /// <summary>The state of a new match.</summary>
        public void Clear()
        {
            _volley = _standPass = 0;
            Spinner = 0;
            Array.Clear(_pending, 0, Pads);
        }

        /// <summary>
        /// E32.g, the follow-up buffer (not in the ROM; the router after <see cref="ClassicPadGestures.Update(Span{byte}, int, ClassicPrgRom, int)"/>
        /// of pad <paramref name="pad"/>, object <paramref name="obj"/>): while the ball is the object's lift (ball movement $0A, owner
        /// `$04D6` = the object; A+B standing, $0E), a lone A or B (`$0570` $40 / $20 without $80) that comes before the falling ball is in
        /// reach (<see cref="ReachHeight"/>) is taken out of `$0570` and given back on the first routed frame the ball is in reach; it is
        /// dropped when the lift ends first. E32.h: it waits for the whole lift (E32.g: 8 frames), so "A+B, then at once B" kicks the
        /// falling ball (T358 and the original kick the air there; the T358 machine matches Core step for step otherwise: NOTES of E32.h).
        /// </summary>
        internal void FollowUp(Span<byte> ram, int pad, int obj)
        {
            var field = new ClassicFieldState(ram);
            var ball = field.Ball;
            ref byte edge = ref new ClassicPadWindow(ram).ActionEdges[pad];
            bool lift = (ball.Movement & 0x7F) == 0x0A && field.LastOwner == obj;
            if (!lift)
            {
                _pending[pad] = 0;
                return;
            }

            bool reach = ball.Descending && ball.HeightHigh == 0 && ball.HeightLow <= ReachHeight;
            if ((edge & 0x80) == 0 && (edge & 0x60) != 0 && !reach)
            {
                _pending[pad] = (byte)(edge & 0x60 | Waiting);
                edge = (byte)(edge & ~0x60);
                return;
            }

            int pending = _pending[pad];
            if (pending == 0) return;
            if (!reach) return;
            edge = (byte)(edge | pending & 0x60);
            _pending[pad] = 0;
        }

        // E42.w: a fresh B during an initialized slide. A may still be held, but
        // simultaneous A+B edges, held B and elbow strikes do not qualify.
        internal static bool KneeFollowUp(ReadOnlySpan<byte> ram, int pad, int obj)
        {
            var cpu = ClassicImage.From(ram);
            var field = new ClassicFieldState(ram);
            if (cpu.MatchFlags != 0 || field.Shootout ||
                (ClassicPadWindow.Pressed(ram, pad) & 0xC0) != 0x40) return false;
            return field.Player(obj).Movement == 0xA3 && (cpu.Slot(obj).Skill & 0x40) != 0;
        }

        // E32.l: the animation requests the pass or shot only if the player still owns the
        // ball at release. Settle into ordinary possession when the juggle would expire
        // during the swing or while the router is still waiting for a possible A+B.
        internal static bool FinishingJuggle(ReadOnlySpan<byte> ram, int owner)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.MatchFlags != 0 || ClassicPadWindow.IsCpuAtOwnerOffset(ram, (byte)owner) ||
                (cpu.Team((owner & 1)).SideFlags & 0x80) == 0) return false;
            // Contact may already have changed LastOwner since the caller captured it.
            var player = new ClassicFieldState(ram).OwnerSlot((byte)owner);
            int move = player.Movement & 0x7F;
            if (move == 9 || move == 0x0A) return true;
            if (move != 1 && move != 0x20 && move != 0x21 && move != 0x0F && move != 0x1D) return false;
            int queued = player.QueuedAction; // A turn can queue the action for one step.
            if (queued == 9 || queued == 0x0A) return true;
            // HumanWindow restores the resident pad after routing. For 12-player games
            // read the owner's $0574 / $0578 gesture bytes from their own record.
            if (ClassicStepState.Current?.Humans is { } humans)
            {
                int human = humans.HumanOf(owner);
                if (human == 0) return false;
                var record = humans.Record(human);
                return (record[4] & 0x60) != 0 && record[5] < PairWindow;
            }
            int pad = ClassicPadWindow.FirstSlot(ram, (byte)owner);
            return pad >= 0 && (ClassicPadWindow.PendingButton(ram, pad) & 0x60) != 0 &&
                ClassicPadWindow.PendingFrames(ram, pad) < PairWindow;
        }

        /// <summary>E32.j: landing on a ground ball from above (ClassicBallContact.FieldPlayer) gives ball $12, then $11.
        /// Player bit $10 ties the feet to its height. On the first landing step $02 still carries the airborne bit.
        /// Exclude a jump away from the ball, which briefly retains the same possession bits.</summary>
        internal static bool StandingOnBall(ReadOnlySpan<byte> ram, int obj)
        {
            var cpu = ClassicImage.From(ram);
            var field = new ClassicFieldState(ram);
            if (obj >= Objects || cpu.MatchFlags != 0 || field.LastOwner != obj || (cpu.Team((obj & 1)).SideFlags & 0x80) == 0) return false;
            var player = field.Player(obj);
            int state = player.StateFlags;
            int ball = field.Ball.Movement & 0x7F;
            return (state & 0x50) == 0x50 && (ball == 0x11 || ball == 0x12)
                && (state < 0x80 || (player.Movement & 0x7F) == 2);
        }

        /// <summary>The existing $37/$38/$39 handlers launch a short hop themselves. Jumping first would
        /// release the ball (Ball8E21) or trigger High Jump. Leave A+B to the ordinary rules.</summary>
        internal int? OnTheBall(ReadOnlySpan<byte> ram, int obj)
        {
            var cpu = ClassicImage.From(ram);
            int edge = cpu.Scratch[0x20] & 0xE0;
            if (edge == 0x40)
            {
                _standPass = obj + 1;
                return 0x39;
            }
            if (edge != 0x20) return null;
            // A short tap is dispatched on release. The previous angle remembers a direction released with B.
            bool aimed = (cpu.Scratch[0x1D] & 0x0F) != 0 ||
                ((cpu.Scratch[0x1D] & 0x40) == 0 && new ClassicFieldState(ram).Player(obj).NewAngle != 0xFF);
            return aimed ? 0x38 : 0x37;
        }

        internal bool IsStandPass(int owner) => _standPass == owner + 1;

        /// <summary>12:$89A0 and the lifetime of the pass command, before the objects run.</summary>
        internal void Tick(ReadOnlySpan<byte> ram)
        {
            if (Spinner != 0) Spinner--;
            if (_standPass == 0) return;
            int obj = _standPass - 1;
            var field = new ClassicFieldState(ram);
            var player = field.Player(obj);
            if (field.LastOwner != obj || (player.StateFlags & 0x40) == 0 ||
                (player.QueuedAction != 0x39 && (player.Movement & 0x7F) != 0x39))
                _standPass = 0;
        }

        /// <summary>
        /// 09:`$BD45`, after the router stored rule action `$0479+X` (pad bits in `$1D`): for actions $32-$35, $42 and $3B the jump volley
        /// flag is set (the action becoming $34 for $42/$35, else $32) or cleared; other actions leave it.
        /// </summary>
        internal void Gate(Span<byte> ram, int x)
        {
            int action = new ClassicFieldState(ram).Player(x).QueuedAction;
            if (!(action >= 0x32 && action < 0x36 || action == 0x42 || action == 0x3B)) return;
            SetVolley(x, Pass(ram, x));
        }

        private static bool Pass(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            var player = new ClassicFieldState(ram).Player(x);
            int wind = cpu.WindLevel;
            if (wind == 0)
            {
                if (cpu.Team((x & 1)).Identity != 0 || cpu.Roster(x) != 2) return false;   // $BDA5: Sadzhi, hard-coded
            }
            else if (wind == 1 && (player.StateFlags & 0x08) == 0) return false;           // $BD62: a runner
            int pad = cpu.Scratch[0x1D] & 0x0F;                                                   // $BD6B
            if (pad == 0 || pad >= 3) return false;
            if ((Direction(ram, x) & 1) != 0) return false;                               // $BD77
            if (player.StateFlags < 0x80) return false;                                      // $BD7E: in the air
            int action = player.QueuedAction;
            new ClassicFieldEditor(ram).SetQueuedAction(x, action == 0x42 || action == 0x35 ? (byte)0x34 : (byte)0x32); // $BD83
            return true;
        }

        /// <summary>04:B77D, the loose-ball rules of a player on the ground (context 0, class 0); T358 changed its entry $0B
        /// (landing, movement $02) from $31 to $07 and turns its entry 8 ($07, B with up/down) into the drill $31 (08:`$8820`).</summary>
        internal const int LooseBallRules = 0xB77D;

        /// <summary>3D:`$7400` after the landing rule $0B: the keeper's $41 needs left or right alone (none: $22, up/down: $28).</summary>
        internal static int LandingRule(ReadOnlySpan<byte> ram, int action)
        {
            var cpu = ClassicImage.From(ram);
            if (action != 0x41) return action;
            int pad = cpu.Scratch[0x1D] & 0x0F;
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
            var cpu = ClassicImage.From(ram);
            for (int i = 1; i >= 0; i--)
            {
                int y = cpu.Scratch[0x43 + i];
                if (y != 0x0A && y != 0x0B) continue;
                var field = new ClassicFieldState(ram);
                var keeper = field.Player(y);
                if ((keeper.Movement & 0x7F) != 0x5C) return true;
                if (Spinner != 0) return false;
                int side = field.Shootout ? 1 : y & 1;
                if (keeper.Facing != (side == 0 ? 0x80 : 0x00)) return true;
                for (int zp = 0x30; zp >= 0x2E; zp -= 2)
                {
                    if (cpu.Scratch[zp] != 0xAB) continue;
                    cpu.Scratch[zp] = SpinnerHitbox & 0xFF;
                    cpu.Scratch[zp + 1] = SpinnerHitbox >> 8;
                    break;
                }
                return true;
            }
            return true;
        }

        /// <summary>3D:`$6710` with A = X: X EOR `$1D`, bit 0 flipped for an odd object while `$57` bit 5.</summary>
        internal static int Direction(ReadOnlySpan<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            int a = x ^ cpu.Scratch[0x1D];
            if (new ClassicFieldState(ram).Shootout && (x & 1) != 0) a ^= 1;
            return a;
        }

        /// <summary>
        /// 0D:`$A09B..$A109`, the hack's skill checks after the dispatch (the caller tested the roster bit; Y = 2 dispatches always).
        /// Returns the new movement, or -1.
        /// </summary>
        internal int Check(Span<byte> ram, int x, int c, int bit, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var field = new ClassicFieldState(ram);
            int state = field.Player(x).StateFlags;
            switch (bit)
            {
                case 0: return c == 0x24 ? 0x2F : -1;
                case 1: return c == 0x19 && ClassicPadWindow.IsCpu(ram, x) ? 0x58 : -1; // E32.m: AI tackle order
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
                    if (((x ^ field.LastOwner) & 1) == 0 || (cpu.MatchFlags & 0x40) != 0) return -1;
                    ClassicVerticalMotion.Launch(ram, x, 1, rom);                         // JSR $9B60 with A = 1
                    return 0x5B;
            }
            return -1;
        }
    }
}
