using System;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using static Kunio.Game.Net.Client.PadBot;
using static Kunio.Game.Net.Client.CoachField;

namespace Kunio.Game.Net.Client
{
    public enum ForwardPress
    {
        None, Screen, Challenge, MatchStrength
    }

    public enum ShotWindow
    {
        Any, KeeperDeep, KeeperCentral, OutsideBox, UnderPressure, KeeperSet
    }

    public enum KeeperRelease
    {
        Short, Clear, Wide, ClearInTraffic, PassShotInTraffic, WideInTraffic, OpenLane
    }

    [Flags]
    public enum KeeperOptions
    {
        None = 0, CatchFast = 1, CatchInTraffic = 2, Gather = 4, JumpLow = 8,
        StayUpright = 16, ShadeNearPost = 32, Screen = 64
    }

    [Flags]
    public enum FinishOptions
    {
        None = 0, ReadRebound = 1, EarlyStrike = 2, CarryThrough = 4, JoinAttack = 8,
        CoverRebound = 16, Behind = 32, ChangeLane = 64, ShiftAim = 128, SwitchShot = 256
    }

    /// <summary>Preferences of the pad controller. None of these tune the simulation.</summary>
    public sealed class CoachPlan
    {
        public CoachPlan(int range, int pressure, int support, int horizon, int keeperLead, int release,
            int depth = 42, int jump = 0, int tackle = 30, bool keeperJump = false, int tactics = 0,
            FinishOptions finishing = FinishOptions.None, KeeperOptions keeping = KeeperOptions.None,
            KeeperRelease distribution = KeeperRelease.Short, int airLead = 0, int airOffset = -5, bool airPass = false,
            ShotWindow window = ShotWindow.Any, int shotDelay = 0, bool repeatRun = false,
            ForwardPress press = ForwardPress.None, CoachOptions options = CoachOptions.None,
            int runFrom = 0, int diveLead = 0, int returnLead = 0, int pressLead = 4)
        {
            PressLead = pressLead;
            RunFrom = runFrom;
            DiveLead = diveLead;
            ReturnLead = returnLead;
            Options = options;
            RepeatRun = repeatRun;
            Press = press;
            Range = range;
            Pressure = pressure;
            Support = support;
            Horizon = horizon;
            KeeperLead = keeperLead;
            Release = release;
            Depth = depth;
            Jump = jump;
            Tackle = tackle;
            KeeperJump = keeperJump;
            Tactics = tactics;
            Finishing = finishing;
            Keeping = keeping;
            Distribution = distribution;
            AirLead = airLead;
            AirOffset = airOffset;
            AirPass = airPass;
            Window = window;
            ShotDelay = shotDelay;
        }

        public int Range { get; }
        public int RunFrom { get; }
        public int PressLead { get; }
        public int DiveLead { get; }
        public int ReturnLead { get; }
        public CoachOptions Options { get; }
        internal bool Uses(CoachOptions option) => (Options & option) != 0;
        public bool RepeatRun { get; }
        public ForwardPress Press { get; }
        public int Pressure { get; }
        public int Support { get; }
        public int Horizon { get; }
        public int KeeperLead { get; }
        public int Release { get; }
        public int Depth { get; }
        public int Jump { get; }
        public int Tackle { get; }
        public bool KeeperJump { get; }
        public int Tactics { get; }
        public FinishOptions Finishing { get; }
        public KeeperOptions Keeping { get; }
        public KeeperRelease Distribution { get; }
        public int AirLead { get; }
        public int AirOffset { get; }
        public bool AirPass { get; }
        public ShotWindow Window { get; }
        public int ShotDelay { get; }
        internal bool Uses(KeeperOptions option) => (Keeping & option) != 0;
        internal bool Uses(FinishOptions option) => (Finishing & option) != 0;
        internal bool GatherLow => Tactics == 2 || Tactics == 4;
        internal bool Direct => Tactics >= 3;

        public static CoachPlan Initial { get; } = new CoachPlan(120, 1, 80, 5, 3, 32);
        // E46.e: the frozen control for training and regression comparisons.
        public static CoachPlan Previous { get; } = new CoachPlan(158, 4, 104, 18, 0, 70, 24, 5, 36, true, 3,
            FinishOptions.ReadRebound | FinishOptions.EarlyStrike,
            KeeperOptions.Gather | KeeperOptions.ShadeNearPost | KeeperOptions.Screen, KeeperRelease.PassShotInTraffic);
        // Preserve E46.f for the aerial training report and the paired Hard benchmark.
        public static CoachPlan Aerial { get; } = WithPress(false, ForwardPress.None);
        public static CoachPlan Pressing { get; } = WithPress(true, ForwardPress.Challenge);
        public static CoachPlan Skilled { get; } = WithSkills(CoachOptions.Repertoire);
        public static CoachPlan Combinations { get; } = WithSkills(CoachOptions.Repertoire | CoachOptions.JumpFinish);
        public static CoachPlan Teamwork { get; } = WithTeamwork(520, 16, 11);
        public static CoachPlan Recovery { get; } = WithTeamwork(520, 16, 11,
            CoachOptions.RecoverDive | CoachOptions.SafeKeeper);
        public static CoachPlan Spacing { get; } = WithTeamwork(520, 16, 11,
            Recovery.Options | CoachOptions.Zones | CoachOptions.KeeperPressure | CoachOptions.Curves);
        public static CoachPlan Defence { get; } = WithTeamwork(520, 16, 11, Spacing.Options | CoachOptions.Defence | CoachOptions.SuperTiming);
        public static CoachPlan Variety { get; } = WithTeamwork(520, 16, 11, Defence.Options | CoachOptions.Variety | CoachOptions.Parries);
        public static CoachPlan Adaptive { get; } = WithTeamwork(520, 16, 11, Variety.Options |
            CoachOptions.AdaptStarts | CoachOptions.SecondWave | CoachOptions.ReadPressure | CoachOptions.Flank);
        public static CoachPlan Returns { get; } = WithTeamwork(520, 16, 11,
            Adaptive.Options | CoachOptions.ParryFirst | CoachOptions.ReadReturn | CoachOptions.TrackPace |
            CoachOptions.CutOff | CoachOptions.OpenOutlet);
        public static CoachPlan Field { get; } = WithTeamwork(520, 16, 11,
            Returns.Options | CoachOptions.LowBlock | CoachOptions.HighOutlet | CoachOptions.GuardLine);
        public static CoachPlan Control { get; } = WithTeamwork(520, 16, 11,
            Field.Options | CoachOptions.EscapePress | CoachOptions.RotateFinish | CoachOptions.Balance | CoachOptions.EarlyMark, pressLead: 8);
        public static CoachPlan Trained { get; } = WithFinishing(FinishOptions.ChangeLane |
            FinishOptions.ShiftAim | FinishOptions.SwitchShot | FinishOptions.Behind);

        public static CoachPlan WithFinishing(FinishOptions extra) =>
            WithPress(true, ForwardPress.Challenge, Control.Options, 520, 16, 11, Control.PressLead, extra);

        public static CoachPlan WithTeamwork(int runFrom, int diveLead, int returnLead, CoachOptions extra = CoachOptions.None, int pressLead = 4) =>
            WithPress(true, ForwardPress.Challenge, Combinations.Options | extra, runFrom, diveLead, returnLead, pressLead);

        public static CoachPlan WithSkills(CoachOptions options) => WithPress(true, ForwardPress.Challenge, options);

        public static CoachPlan WithPress(bool repeatRun, ForwardPress press, CoachOptions options = CoachOptions.None,
            int runFrom = 0, int diveLead = 0, int returnLead = 0, int pressLead = 4,
            FinishOptions extra = FinishOptions.None) =>
            new CoachPlan(158, 4, 104, 18, 0, 70, 24, 5, 36, true, 3,
            FinishOptions.ReadRebound | FinishOptions.EarlyStrike | extra,
            KeeperOptions.Gather | KeeperOptions.ShadeNearPost | KeeperOptions.Screen, KeeperRelease.PassShotInTraffic,
            airLead: 9, airOffset: 0, airPass: true, window: ShotWindow.Any, shotDelay: 9,
            repeatRun: repeatRun, press: press, options: options,
            runFrom: runFrom, diveLead: diveLead, returnLead: returnLead, pressLead: pressLead);
    }

    /// <summary>One instance per team per match. Advance once per logic step, with the same
    /// observations for both sides. Human input can overwrite any of the six results.</summary>
    public sealed partial class CoachTeam
    {
        private readonly CoachPlan _plan;
        private readonly CoachField _field;
        private readonly int _side, _teamId;
        private readonly TeamRecord _record;
        private TeamLineup _lineup;
        private readonly BallTrack _track = new BallTrack();
        private readonly int[] _cooldown = new int[6], _run = new int[6], _heading = new int[6];
        private readonly PitchPoint[] _targets = new PitchPoint[5];
        private readonly int[] _cost = new int[5];
        private int _step, _danger, _attacking, _risk, _possessor = -1, _carry;
        private int _pressureTicks, _pressUntil;
        internal bool Pinned => _step < _pressUntil;

        public CoachTeam(int side, TeamRecord record, int teamId, TeamLineup lineup, CoachPlan? plan = null,
            ClassicViewRule view = ClassicViewRule.Wide)
        {
            if ((uint)side > 1) throw new ArgumentOutOfRangeException(nameof(side));
            _field = new CoachField(side, view);
            _side = side;
            _teamId = teamId;
            _record = record;
            _lineup = lineup;
            _plan = plan ?? CoachPlan.Trained;
        }

        public TeamLineup Break(ReadOnlySpan<byte> ram)
        {
            int lead = Score(ram, _side) - Score(ram, _side ^ 1);
            // Even at a draw, react to sustained pressure or a lack of penetration.
            int strategy = lead != 0 ? -Math.Sign(lead) :
                _danger > _attacking ? -1 : _attacking > _danger ? 1 : 0;
            _lineup = CoachLineup.Pick(_record, _teamId, _side, strategy, _plan.Tactics != 0);
            _danger = _attacking = 0;
            _pressureTicks = _pressUntil = 0;
            _attackRead.Reset();
            Array.Clear(_caution, 0, 5);
            Array.Clear(_warnings, 0, 5);
            Array.Clear(_lastChallenge, 0, 5);
            _track.Clear();
            ResetFeedback();
            ResetSkills();
            ResetTeamwork();
            ResetCurves();
            ResetZones();
            return _lineup;
        }

        public void Play(ReadOnlySpan<byte> ram, HumanControl humans, Span<byte> inputs) =>
            Play(ram, humans, inputs, (1 << TeamLineup.Positions) - 1);

        internal void Play(ReadOnlySpan<byte> ram, HumanControl humans, Span<byte> inputs, int positions)
        {
            if (inputs.Length != HumanControl.Humans) throw new ArgumentException("Expected 12 human pads.", nameof(inputs));
            _field.Observe(ram);
            ChangedFinish = false;
            Array.Clear(_intent, 0, _intent.Length);
            _step++;
            if (_plan.Uses(CoachOptions.AdaptStarts)) ObserveResults();
            if (_plan.Uses(CoachOptions.Variety)) ReadOpening(humans);
            bool open = _field.Live && !_field.Kickoff;
            if (_plan.Uses(FinishOptions.ChangeLane | FinishOptions.ShiftAim | FinishOptions.SwitchShot))
                _attackRead.Observe(_field, _side, _step, open);
            var image = new ClassicMatchState(ram);
            bool setPiece = image.Screen == 0 && image.Subscreen == 6;
            bool ourCorner = setPiece && _plan.Uses(CoachOptions.Zones) && CornerGuard.IsCorner(ram) && (image.LastOwner & 1) == _side;
            if (!open) _cornerUntil = ourCorner ? _step + 55 : 0;
            if (_plan.Tactics != 0 && _field.Restart) ReadRestart();
            if (open) ReadPlay();
            else
            {
                _track.Clear();
                _pressureTicks = 0;
                _possessor = -1;
                if (_plan.Tactics != 0) ResetPlay();
            }
            for (int p = 0; p < 6; p++)
            {
                if ((positions & (1 << p)) == 0) continue;
                int obj = ObjectAt(p), human = humans.HumanOf(obj);
                if (human == 0) continue;
                if (_cooldown[p] > 0) _cooldown[p]--;
                int pad;
                if (open) pad = _plan.Tactics != 0 ? PlayRole(p, obj) : Decide(p, obj);
                else
                {
                    _run[p] = _cooldown[p] = 0;
                    if (setPiece)
                    {
                        // The normal set-piece routine controls the taker. Clear a path to the
                        // ball instead of leaving a crowd at the post (10 vs 4, seed 10005).
                        int lane = p == 0 ? 0 : (p % 2 == 1 ? -1 : 1);
                        int depth = Math.Clamp(_field[Ball].X + (p < 3 ? 90 : -90), 150, 650);
                        pad = p == TeamLineup.Goalkeeper ? Move(p, At(p), new PitchPoint(32, Centre), 6)
                            : _plan.Uses(CoachOptions.RecoverDive) && DownAfterDive(p, obj, At(p)) ? 0
                            : _plan.Uses(CoachOptions.Zones) ? RestartShape(p, ourCorner && image.LastOwner != obj)
                            : Move(p, At(p), new PitchPoint(depth, Centre + lane * 74), 8);
                    }
                    else if (image.Screen == 0 && image.Subscreen == 1 &&
                        image.Restart >= 1 && image.Restart < ClassicKickoffSetup.PenaltyRestart && obj == (image.LeftFlags & 1))
                    {
                        // All three free kick formations start 32 pixels behind
                        // the ball. RestartCalls still handles a partner's Select.
                        pad = Forward;
                    }
                    else
                    {
                        bool allowed = _field.Kickoff ? _field.Owner == obj : image.Subscreen > 2;
                        pad = allowed && _step % 8 == 0 ? A : 0;
                        if (_plan.Uses(CoachOptions.Variety) && _field.Kickoff && allowed)
                            pad |= _openingDirection;
                    }
                }
                if (open && p < 5 && _plan.Uses(CoachOptions.Curves)) pad = CurvePad(p, obj, pad);
                if (open && p < 5 && _plan.Uses(CoachOptions.RecoverDive)) RememberChallenge(p, pad);
                if (open && _plan.Uses(CoachOptions.Variety) && p < Screen && _field.Owner == obj &&
                    (pad & (A | B)) == (A | B) && (pad & (Up | Down)) != 0 && At(p).Z == 0)
                    _jumpStart = _step;
                inputs[human - 1] = (byte)pad;
            }
        }

        private int ObjectAt(int p) => _side + p * 2;
        private PitchPoint At(int p) => _field[ObjectAt(p)];
        private int Forward => _side == 0 ? Right : Left;
        private bool Ours => _field.Owner >= 0 && (_field.Owner & 1) == _side;
        private string Role(int p) => CoachLineup.Role(_lineup.Formation, p);

        // A striker camping beside our keeper while the ball is upfield
        // leaves room to pin their defence in turn. Ignore brief runs through
        // the area. Renew the adjustment only under persistent pressure.
        private void ReadKeeperMark(PitchPoint ball)
        {
            var keeper = At(TeamLineup.Goalkeeper);
            if (ball.X > 300 && keeper.X < 90)
            {
                for (int o = 1 - _side; o < 10; o += 2)
                    if (keeper.Distance(_field[o]) < (_plan.Uses(CoachOptions.EarlyMark) ? 68 : 48))
                    {
                        if (++_pressureTicks >= 24) _pressUntil = _step + 1500;
                        return;
                    }
            }
            _pressureTicks = 0;
        }

        private void ReadPlay()
        {
            PitchPoint ball = _field[Ball];
            if (_plan.Uses(CoachOptions.GuardLine)) ReadKeeperMark(ball);
            _track.Watch(ball, _field.SeeBall);
            if (_plan.Uses(CoachOptions.Curves)) ReadCurves();
            if (_plan.Options != CoachOptions.None) ReadSituation(ball);
            int owner = _field.Owner;
            if (owner != _possessor || !_field.SeeBall || _field.Restart) _escapeCarrier = -1;
            _carry = _possessor == owner ? _carry + 1 : 0;
            _possessor = owner;
            if (ball.X < 240 && !Ours) _danger++;
            if (ball.X > Length - 240 && Ours) _attacking++;
            _risk = _field.FinalHalf ? -Math.Sign(_field.Lead) * (_field.Seconds <= 30 ? 2 : 1) : 0;
            if (_plan.Tactics != 0) ReadAttack(ball);
            if (Ours)
            {
                if (_plan.Uses(CoachOptions.Zones)) ResetZones();
                return;
            }
            for (int p = 0; p < 5; p++)
            {
                int horizon = owner < 0 ? _plan.Horizon : Math.Min(4, _plan.Horizon);
                PlayerCard card = CoachLineup.Card(_record, _teamId, _lineup.Characters[p]);
                int pace = card.Speed == 0 ? 4 : 3;
                if (_plan.Uses(CoachOptions.TrackPace)) pace = ApproachPace(p, pace);
                (_targets[p], _cost[p]) = _track.Intercept(At(p), horizon, pace);
                if (owner >= 0 && _carrierPace >= 2 && At(p).Distance(ball) > 48 && At(p).X < ball.X)
                {
                    _targets[p] = _cut;
                    _cost[p] = At(p).Distance(_cut);
                }
            }
            if (_plan.Uses(CoachOptions.Zones)) AssignZones(ball);
        }

        private int Decide(int p, int obj)
        {
            PitchPoint here = At(p), ball = _field[Ball];
            if (_field.Owner == obj) return Carry(p, here);
            if (p == TeamLineup.Goalkeeper) return Guard(here, ball);
            if (!Ours)
            {
                int rank = 0;
                for (int i = 0; i < 5; i++)
                    if (_cost[i] < _cost[p] || (_cost[i] == _cost[p] && i < p)) rank++;
                int press = Math.Clamp(_plan.Pressure + (ball.X < 270 ? 1 : 0) + _risk, 1, 5);
                if (rank < press)
                {
                    PitchPoint target = _targets[p];
                    // Send the second player to cut off the carrier's route to the net.
                    if (rank > 0 && _field.Owner >= 0 && here.Distance(ball) > 40)
                        target = new PitchPoint(target.X - rank * 28, (target.Y + Centre) / 2);
                    int pad = Move(p, here, target, 4);
                    if (_field.Owner >= 0 && here.Distance(ball) < _plan.Tackle && Math.Abs(ball.Y - here.Y) < 14)
                        pad |= Tap(p, B);
                    return pad;
                }
            }
            // Maintain two passing lanes, one central outlet and staggered cover.
            string role = Role(p);
            int offset = role == "FW" ? _plan.Support : role == "MF" ? -30 : -174;
            if (!Ours) offset -= role == "FW" ? 85 : 46;
            int x = Math.Clamp(ball.X + offset + _risk * 40, role == "FW" ? 238 : 80, role == "DF" ? 478 : 700);
            int lane = p == 0 ? 0 : (p == 1 || p == 3 ? -1 : 1);
            int y = Math.Clamp(Centre + lane * (role == "DF" ? 53 : 79) + (ball.Y - Centre) / 3, 65, 328);
            return Move(p, here, new PitchPoint(x, y), 10);
        }

        private int Carry(int p, PitchPoint here)
        {
            if (p == TeamLineup.Goalkeeper || _field.Restart) return Forward | Tap(p, A);
            int gap = Length - here.X;
            int threat = int.MaxValue;
            for (int o = 1 - _side; o < 12; o += 2)
                if (_field[o].X >= here.X - 12) threat = Math.Min(threat, here.Distance(_field[o]));
            // Lower-contact players look for the outlet sooner. A forward with an
            // uncontested lane can close in before shooting. Clear danger under pressure.
            PlayerCard card = CoachLineup.Card(_record, _teamId, _lineup.Characters[p]);
            int release = _plan.Release + 20 - card.Strength;
            int range = _plan.Range + (threat <= release ? 64 : 0) + (_risk > 0 ? 25 : 0);
            if (threat > 100 && _risk <= 0) range = Math.Min(range, 275);
            if (gap <= range && Math.Abs(here.Y - Centre) < 105)
            {
                int dy = Centre - here.Y;
                if (_plan.Jump > 0 && gap > 70 && _carry < _plan.Jump && here.Z < 28)
                    return Forward | Vertical(dy) | Tap(p, A | B);
                return Forward | (Math.Abs(dy) > 45 ? Vertical(dy) : 0) | Tap(p, B);
            }
            if (_carry > 2 && threat < release)
            {
                int best = 0, pass = 0;
                for (int i = 0; i < 5; i++)
                {
                    if (i == p) continue;
                    PitchPoint mate = At(i);
                    int gain = mate.X - here.X;
                    if (gain < 12 || here.Distance(mate) > 188) continue;
                    int space = 72;
                    for (int o = 1 - _side; o < 12; o += 2) space = Math.Min(space, mate.Distance(_field[o]));
                    int value = gain + space * 2 - Math.Abs(mate.Y - Centre) / 2;
                    if (space < 20 || value <= best) continue;
                    best = value;
                    pass = Forward | (Math.Abs(mate.Y - here.Y) > gain / 2 ? Vertical(mate.Y - here.Y) : 0);
                }
                if (pass != 0) return pass | Tap(p, A);
            }
            return Move(p, here, new PitchPoint(Length, Centre), 8);
        }

        private int Guard(PitchPoint here, PitchPoint ball)
        {
            const int keeper = TeamLineup.Goalkeeper;
            int y = Centre + (ball.Y - Centre) / 3;
            if (!Ours && _field.Owner < 0 && _track.Vx < 0 && ball.X >= here.X - 8)
            {
                int t = Math.Max(0, (ball.X - here.X) / -_track.Vx);
                y = _track.At(t).Y;
                if ((t <= _plan.KeeperLead || ball.X - here.X <= 24) && Math.Abs(y - Centre) < 73)
                {
                    int dy = y - here.Y;
                    if (Math.Abs(dy) > 12) return Vertical(dy) | Tap(keeper, A | B);
                    if (_plan.KeeperJump) return Tap(keeper, A | B);
                    return Forward | Tap(keeper, B);
                }
            }
            else if (!Ours && ball.X < 76 && Math.Abs(ball.Y - Centre) < 50)
                return Move(keeper, here, ball, 3) | Tap(keeper, A);
            return Move(keeper, here, new PitchPoint(_plan.Depth, Math.Clamp(y, 158, 234)), 4);
        }

        private int Tap(int p, int button)
        {
            if (_cooldown[p] != 0) return 0;
            _cooldown[p] = 6;
            return button;
        }

        private static int Vertical(int dy) => dy < 0 ? Up : Down;

        private int Move(int p, PitchPoint here, PitchPoint target, int zone)
        {
            int dx = target.X - here.X, dy = target.Y - here.Y;
            int pad = Math.Abs(dx) <= zone ? 0 : dx > 0 ? Forward : (Forward ^ 3);
            if (Math.Abs(dy) > zone) pad |= Vertical(dy);
            // A tackle or a ball action can interrupt a run without changing the
            // desired heading. Release and re-tap on long approaches. Give a
            // keeper more room to brake, especially when returning to the line.
            int heading = pad & 3;
            if (heading == 0 || heading != _heading[p]) _run[p] = 0;
            _heading[p] = heading;
            bool keeper = p == TeamLineup.Goalkeeper;
            if (_plan.RepeatRun && (!keeper || _plan.Uses(CoachOptions.SafeKeeper)))
            {
                if (heading != 0 && Math.Abs(dx) > (keeper ? 22 : 12) && _run[p]++ % 3 == 1) return 0;
            }
            else if (Math.Abs(dx) > 45 && ++_run[p] == 2) return 0;
            return pad;
        }
    }
}
