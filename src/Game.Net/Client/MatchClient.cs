using System;
using Kunio.Game.Net.Client.Rollback;
using Kunio.Game.Net.Client.Timing;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;

namespace Kunio.Game.Net.Client
{
    /// <summary>
    /// The match side of a client (E5.i; the Godot client drives the same class in E5.m): from Start on it runs the
    /// <see cref="RollbackSession"/> on the <see cref="ClientStepClock"/>, samples the own pad, sends Input after every step and
    /// Ping every 250 ms, takes Confirmed and the Ping replies, and keeps the input delay in step with <see cref="ClientTiming"/>.
    /// Engine free; the owner calls <see cref="Tick(long, byte)"/> or supplies a step-indexed pad source and passes every match
    /// message to <see cref="OnMessage"/>.
    /// <para>Resync (NETPLAY.md §9, E5.j): a hash mismatch (<see cref="RollbackSession.Desync"/>) or a confirmed edge that cannot move
    /// (<see cref="RollbackSession.Stuck"/>) sends one ResyncRequest; the server's State is loaded when it comes, and only then may
    /// another request go out.</para>
    /// </summary>
    public sealed class MatchClient
    {
        private readonly Action<Message> _send;
        private long _lastPing = -ClientTiming.PingIntervalMs;
        private int _heldStep = -1;
        private bool _resyncPending;
        private long _inputAt;
        private bool _resendInput;
        private readonly bool _repeatInputs;

        /// <summary>The newest Input goes out once more this long after it, when no newer one went out (E25.o).</summary>
        public const int ResendMs = 25;

        /// <param name="match">The match built from <paramref name="start"/> (its hash must be the start state's).</param>
        /// <param name="human">The own human number (1-12), 0 for a spectator.</param>
        /// <param name="timing">The link estimate, already fed with the lobby's Ping replies.</param>
        /// <param name="nowMs">The local time now (Start just arrived).</param>
        /// <param name="send">Sends a message to the server.</param>
        /// <param name="repeatInputs">Repeat the latest input for datagram loss recovery.</param>
        public MatchClient(INetMatch match, Start start, int human, ClientTiming timing, long nowMs, Action<Message> send, bool repeatInputs = true)
        {
            if (match is null) throw new ArgumentNullException(nameof(match));
            if (start is null) throw new ArgumentNullException(nameof(start));
            Timing = timing ?? throw new ArgumentNullException(nameof(timing));
            _send = send ?? throw new ArgumentNullException(nameof(send));
            _repeatInputs = repeatInputs;
            if (match.Hash() != start.StartStateHash) throw new InvalidOperationException("The match is not the server's start state.");
            Timing.SetMatchRate(start.Config.SimulationFps);
            // E42.q.1: keep the original 20 Hz prediction horizon in real time. Four steps
            // at 60 Hz cannot even cover one 110 ms round trip, so all inputs can arrive late.
            int window = RollbackSession.DefaultWindow * Core.Flow.MatchRate.FramesPerStep(20)
                / Core.Flow.MatchRate.FramesPerStep(start.Config.SimulationFps);
            Session = new RollbackSession(match, human, timing.InputDelay, window);

            // Step 0 is due at the server's T0; the client starts its lead ahead of it (§6), so its first inputs are already on time.
            long t0 = nowMs + unchecked((int)(start.StepZeroTimeMs - timing.ServerNowMs((uint)nowMs)));
            long lead = (long)(timing.TargetLead - timing.InputDelay) * Timing.StepMicros / 1000;
            Clock = new ClientStepClock(t0 > lead ? t0 - lead : 0);
            Session.Desync += (step, local, server) =>
            {
                Log?.Invoke($"desync at step {step}: hash {local:X16}, server {server:X16}");
                RequestResync(step, ResyncReason.Desync);
            };
        }

        /// <summary>A line for the client's log (desync and resync, with the step and both hashes).</summary>
        public event Action<string>? Log;

        /// <summary>ResyncRequests sent.</summary>
        public int ResyncRequests { get; private set; }

        public RollbackSession Session { get; }
        public ClientTiming Timing { get; }
        public ClientStepClock Clock { get; }

        /// <summary>Steps that were due but held because the rollback window was full (each step counted once).</summary>
        public int HeldSteps { get; private set; }

        /// <summary>Runs what is due at <paramref name="nowMs"/>; <paramref name="pad"/> is the own pad now (ignored for a
        /// spectator).</summary>
        public void Tick(long nowMs, byte pad) => TickCore(nowMs, pad, null);

        /// <summary>Polls the source once for each writable local step, including catch-up.
        /// The argument is the absolute target step including input delay.</summary>
        public void Tick(long nowMs, Func<int, byte> sample) =>
            TickCore(nowMs, 0, sample ?? throw new ArgumentNullException(nameof(sample)));

        private void TickCore(long nowMs, byte pad, Func<int, byte>? sample)
        {
            if (nowMs - _lastPing >= ClientTiming.PingIntervalMs)
            {
                _lastPing = nowMs;
                _send(Timing.Request((uint)nowMs, Session.Present));
            }

            if (Session.Stuck) RequestResync(Session.ConfirmedSteps, ResyncReason.Stuck);
            if (Session.NewestReceived - Session.Present >= Server.ServerCore.EarlySteps && CatchUp(nowMs)) return;
            int delay = Timing.InputDelay;
            if (delay != Session.Delay) Session.SetDelay(delay > Session.Delay ? Session.Delay + 1 : Session.Delay - 1);
            while (Clock.Ready(nowMs))
            {
                if (sample == null && Session.Human != 0) Session.AddLocalInput(pad);
                if (!Session.TryAdvance(sample))
                {
                    if (_heldStep != Session.Present && !Session.InHeldBreak) HeldSteps++;  // a held break is not a rollback hold
                    _heldStep = Session.Present;
                    break;
                }

                Clock.Advance(Session.Match.Frames, Timing.StepPeriodScale);
                if (Session.OwnInput() is Input input)
                {
                    _send(input);
                    _inputAt = nowMs;
                    _resendInput = _repeatInputs;
                }
            }

            if (_resendInput && nowMs - _inputAt >= ResendMs)
            {
                _resendInput = false;
                if (Session.OwnInput() is Input again) _send(again);                    // what is still unconfirmed now
            }
        }

        // After a stall the regular clock correction (2%) can leave every pad too late
        // for a minute. Drain only contiguous server-owned steps beyond the server's
        // normal early-confirmation allowance. Never sample or resend pads for this past.
        // Return true when this tick has spent its work budget.
        private bool CatchUp(long nowMs)
        {
            int frames = 0;
            while (Session.Present == Session.ConfirmedSteps && Session.HasConfirmedPresent &&
                frames < ClientStepClock.MaxLagFrames && Session.TryAdvance())
                frames += Session.Match.Frames;
            if (frames == 0) return false;
            _resendInput = false;
            ResumeFromServer(nowMs);
            return frames >= ClientStepClock.MaxLagFrames;
        }

        private void ResumeFromServer(long nowMs)
        {
            // The drained edge reaches us one network leg late. Allow another leg for
            // our next fresh input, bounded by the available rollback window.
            int ahead = Math.Min(Session.Window - 1, Timing.TargetLead * 2);
            long due = nowMs - (long)ahead * Timing.StepMicros / 1000;
            Clock.Rebase(Math.Max(0, due));
        }

        private void RequestResync(int step, ResyncReason reason)
        {
            if (_resyncPending) return;
            _resyncPending = true;
            ResyncRequests++;
            _send(new ResyncRequest(step, reason));
        }

        /// <summary>A message from the server: Confirmed and Ping replies are taken, the rest is the caller's.</summary>
        public bool OnMessage(Message message, long nowMs)
        {
            switch (message)
            {
                case Confirmed confirmed:
                    Session.OnConfirmed(confirmed);
                    return true;
                case Ping ping:
                    Timing.OnPong(ping.EchoTimeMs, ping.SenderTimeMs, (uint)nowMs, ping.SenderStep, Session.Present);
                    return true;
                case State state:
                    _resyncPending = false;
                    bool jump = Session.Present <= state.Step;
                    bool loaded = Session.Resync(state.Step, state.Snapshot);
                    if (loaded && jump) ResumeFromServer(nowMs);

                    Log?.Invoke(loaded ? $"resync: state before step {state.Step} loaded, hash {Session.Match.Hash():X16} at present {Session.Present}"
                        : $"resync: state before step {state.Step} is too old for the kept history");
                    return true;
                default:
                    return false;
            }
        }
    }
}
