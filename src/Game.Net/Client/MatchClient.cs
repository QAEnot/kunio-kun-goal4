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
    /// Engine free; the owner calls <see cref="Tick"/> often (every few milliseconds) with the current pad and passes every match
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
            Session = new RollbackSession(match, human, timing.InputDelay);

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
        public void Tick(long nowMs, byte pad)
        {
            if (nowMs - _lastPing >= ClientTiming.PingIntervalMs)
            {
                _lastPing = nowMs;
                _send(new Ping((uint)nowMs, 0, Session.Present));
            }

            if (Session.Stuck) RequestResync(Session.ConfirmedSteps, ResyncReason.Stuck);
            int delay = Timing.InputDelay;
            if (delay != Session.Delay) Session.SetDelay(delay > Session.Delay ? Session.Delay + 1 : Session.Delay - 1);
            while (Clock.Ready(nowMs))
            {
                if (Session.Human != 0) Session.AddLocalInput(pad);
                if (!Session.TryAdvance())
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
                    if (loaded && jump)
                    {
                        // A reconnect (E5.k) or a client far behind: the present is the server's step now; run the lead at once.
                        long catchUp = nowMs - (long)(Timing.TargetLead + 1) * Timing.StepMicros / 1000;
                        Clock.Rebase(catchUp > 0 ? catchUp : 0);
                    }

                    Log?.Invoke(loaded ? $"resync: state before step {state.Step} loaded, hash {Session.Match.Hash():X16} at present {Session.Present}"
                        : $"resync: state before step {state.Step} is too old for the kept history");
                    return true;
                default:
                    return false;
            }
        }
    }
}
