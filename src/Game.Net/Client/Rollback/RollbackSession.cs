using System;
using System.Collections.Generic;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;

namespace Kunio.Game.Net.Client.Rollback
{
    /// <summary>
    /// The client simulation of NETPLAY.md §7.2 (E5.g) for one client, engine-free: the Godot client (E5.m) calls
    /// <see cref="AddLocalInput"/> and <see cref="TryAdvance"/> once per local step, feeds every Confirmed to <see cref="OnConfirmed"/>,
    /// sends <see cref="OwnInput"/> and renders <see cref="Match"/>.
    /// <list type="bullet">
    /// <item>The own pad sampled at local step s is used for step s + <see cref="Delay"/>.</item>
    /// <item>Other humans are predicted: the byte of the newest confirmed step received (0 before any). Commands are never
    /// predicted.</item>
    /// <item>A snapshot is taken before every simulated step from the oldest unconfirmed one on. When a confirmed step differs from what
    /// was simulated (other inputs, or any command), the state before it is loaded and every step up to the present is simulated again.
    /// </item>
    /// <item>At most <see cref="Window"/> + <see cref="Delay"/> steps are simulated past the confirmed ones; then
    /// <see cref="TryAdvance"/> holds (returns false) until confirmations arrive.</item>
    /// <item>The state after each confirmed step is hashed (<see cref="StepConfirmed"/>); a server hash (every 20 steps) that differs
    /// raises <see cref="Desync"/> (§9).</item>
    /// <item>A resync (E5.j) loads the server's state before a step with <see cref="Resync"/>: it becomes the confirmed edge and the
    /// predicted steps run again from it.</item>
    /// </list>
    /// </summary>
    public sealed class RollbackSession
    {
        public const int DefaultWindow = 4;
        public const int MaxDelay = 8;

        private const int Humans = LobbyState.Humans;
        private const int Ring = 64;                                     // > window + delay + the 8-step Confirmed redundancy

        private sealed class Slot
        {
            public int Step = -1;
            public ReadOnlyMemory<byte> Snapshot;                        // the state before the step
            public readonly byte[] Used = new byte[Humans];              // inputs it was simulated with
            public bool UsedConfirmed;                                   // simulated with the confirmed inputs and commands
            public ulong HashAfter;
        }

        private readonly Slot[] _slots = new Slot[Ring];
        private readonly Dictionary<int, ConfirmedStep> _confirmed = new Dictionary<int, ConfirmedStep>();
        private readonly Dictionary<int, ulong> _serverHashes = new Dictionary<int, ulong>();
        private readonly Dictionary<int, ulong> _localHashes = new Dictionary<int, ulong>();
        private readonly byte[] _own = new byte[Ring];
        private readonly int[] _ownStep = new int[Ring];
        private bool _delayRaised;
        private readonly byte[] _latest = new byte[Humans];             // the newest confirmed step's inputs: the prediction
        private readonly byte[] _inputs = new byte[Humans];
        private readonly ConfirmedStep?[] _past = new ConfirmedStep?[Ring];    // confirmed steps behind the edge, for a resync
        private readonly int[] _pastStep = new int[Ring];

        /// <param name="match">The match at the state before step 0 (as Start built it).</param>
        /// <param name="human">This client's human number 1-12, or 0 for a spectator (no own input).</param>
        /// <param name="delay">Input delay d (0 or 1, §6).</param>
        /// <param name="window">Rollback window W (§6).</param>
        public RollbackSession(INetMatch match, int human, int delay = 0, int window = DefaultWindow)
        {
            Match = match ?? throw new ArgumentNullException(nameof(match));
            if (human < 0 || human > Humans) throw new ArgumentOutOfRangeException(nameof(human));
            if (delay < 0 || delay > MaxDelay) throw new ArgumentOutOfRangeException(nameof(delay));
            if (window < 0 || window + delay > 16) throw new ArgumentOutOfRangeException(nameof(window));
            Human = human;
            Delay = delay;
            Window = window;
            for (int i = 0; i < Ring; i++)
            {
                _slots[i] = new Slot();
                _ownStep[i] = -1;
                _pastStep[i] = -1;
            }
        }

        /// <summary>The simulation; its state is the present (the newest predicted step).</summary>
        public INetMatch Match { get; }

        public int Human { get; private set; }

        internal void JoinFromStands(int human)
        {
            if (Human != 0 || human < 1 || human > Humans) throw new InvalidOperationException();
            Human = human;
        }
        public int Delay { get; private set; }
        public int Window { get; }

        /// <summary>The next step to simulate: steps 0 .. Present − 1 have run.</summary>
        public int Present { get; private set; }

        /// <summary>Steps 0 .. Confirmed − 1 ran with their confirmed inputs and commands.</summary>
        public int ConfirmedSteps { get; private set; }

        /// <summary>The newest confirmed step received (−1: none): the Input's "last confirmed step seen".</summary>
        public int NewestReceived { get; private set; } = -1;

        /// <summary>The next unsimulated step has authoritative inputs, even if later packets arrived out of order.</summary>
        internal bool HasConfirmedPresent => _confirmed.ContainsKey(Present);

        public int Rollbacks { get; private set; }
        public int ResimulatedSteps { get; private set; }

        /// <summary>Confirmed steps ignored because they were more than 64 steps ahead of the confirmed edge.</summary>
        public int TooFarAhead { get; private set; }

        /// <summary>Server states loaded by <see cref="Resync"/>.</summary>
        public int Resyncs { get; private set; }

        /// <summary>The confirmed edge cannot move by itself: a missing confirmed step lies <see cref="GapSteps"/> or more behind the
        /// newest received one (the redundancy of Confirmed no longer covers it), or a confirmed step came too far ahead. Only a
        /// resync from <see cref="ConfirmedSteps"/> helps.</summary>
        public bool Stuck => TooFarAhead > _tooFarSeen || NewestReceived - ConfirmedSteps >= GapSteps && !_confirmed.ContainsKey(ConfirmedSteps);

        /// <summary>Two Confirmed redundancies (2 × 8 steps): later steps have arrived, the missing one will not.</summary>
        public const int GapSteps = 2 * Confirmed.MaxSteps;

        private int _tooFarSeen;

        /// <summary>A step became confirmed: the step and the hash of the state after it.</summary>
        public event Action<int, ulong>? StepConfirmed;

        /// <summary>The server's hash of a step differs from ours: the step, ours, the server's.</summary>
        public event Action<int, ulong, ulong>? Desync;

        /// <summary>The own pad sampled at this local step: used for step <see cref="Present"/> + <see cref="Delay"/>.</summary>
        public void AddLocalInput(byte pad)
        {
            if (Human == 0) throw new InvalidOperationException("A spectator has no input.");
            int step = Present + Delay;
            if (_ownStep[Mod(step)] == step) return;                                   // d was lowered: this step already has its input
            _own[Mod(step)] = pad;
            _ownStep[Mod(step)] = step;
            if (_delayRaised)
            {
                _delayRaised = false;                                                   // d was raised: the skipped step gets the same pad
                int gap = step - 1;
                if (gap >= Present && _ownStep[Mod(gap)] != gap)
                {
                    _own[Mod(gap)] = pad;
                    _ownStep[Mod(gap)] = gap;
                }
            }
        }

        /// <summary>Changes the input delay d by at most 1 between steps (NETPLAY.md §6, E5.h). Raising it leaves one step without a
        /// sample: the next sample fills it too. Lowering it points the next sample at a step that already has one: that sample is
        /// dropped. Either way every step gets exactly one own input.</summary>
        public void SetDelay(int delay)
        {
            if (delay < 0 || delay > MaxDelay || delay - Delay > 1 || Delay - delay > 1)
                throw new ArgumentOutOfRangeException(nameof(delay));
            if (delay > Delay) _delayRaised = true;
            else if (delay < Delay) _delayRaised = false;
            Delay = delay;
        }

        /// <summary>The Input message with every own input the server has not confirmed yet (at most <see cref="Input.MaxPads"/>, the
        /// newest); null when there is none.</summary>
        public Input? OwnInput()
        {
            if (Human == 0) return null;
            int last = Present + Delay;
            while (last >= 0 && _ownStep[Mod(last)] != last) last--;
            int first = NewestReceived + 1;
            if (last < first) return null;
            if (last - first + 1 > Input.MaxPads) first = last - Input.MaxPads + 1;
            var pads = new byte[last - first + 1];
            for (int s = first; s <= last; s++) pads[s - first] = _ownStep[Mod(s)] == s ? _own[Mod(s)] : (byte)0;
            return new Input(Human, first, pads, NewestReceived);
        }

        /// <summary>Takes a Confirmed message (in any order, repeated steps ignored) and rolls back if a step was mispredicted.</summary>
        public void OnConfirmed(Confirmed message)
        {
            if (message is null) throw new ArgumentNullException(nameof(message));
            for (int i = 0; i < message.Steps.Count; i++) AddConfirmed(message.FirstStep + i, message.Steps[i]);
            if (message.Hash is StepHash hash && !_serverHashes.ContainsKey(hash.Step))
            {
                _serverHashes[hash.Step] = hash.Hash;
                CompareHash(hash.Step);
            }

            Reconcile();
        }

        /// <summary>One confirmed step (the message form is <see cref="OnConfirmed(Confirmed)"/>).</summary>
        public void OnConfirmed(int step, ConfirmedStep confirmed)
        {
            if (confirmed is null) throw new ArgumentNullException(nameof(confirmed));
            AddConfirmed(step, confirmed);
            Reconcile();
        }

        /// <summary>
        /// Loads the server's state <paramref name="snapshot"/> from before step <paramref name="step"/> (every earlier step confirmed;
        /// NETPLAY.md §9) as the confirmed edge and simulates every step up to the present again (or jumps the present to
        /// <paramref name="step"/> when it lies ahead). Steps from <paramref name="step"/> on are confirmed and announced
        /// (<see cref="StepConfirmed"/>) again with the new hashes. False (nothing changes) when <paramref name="step"/> lies further
        /// behind the confirmed edge than the kept history (the caller asks again).
        /// </summary>
        public bool Resync(int step, ReadOnlySpan<byte> snapshot)
        {
            if (step < 0) throw new ArgumentOutOfRangeException(nameof(step));
            for (int s = step; s < ConfirmedSteps; s++)
                if (_pastStep[Mod(s)] != s) return false;
            for (int s = step; s < ConfirmedSteps; s++) _confirmed[s] = _past[Mod(s)]!;

            var stale = new List<int>();
            foreach (int s in _confirmed.Keys) if (s < step) stale.Add(s);
            foreach (int s in stale) _confirmed.Remove(s);
            stale.Clear();
            foreach (int s in _serverHashes.Keys) if (s < step) stale.Add(s);
            foreach (int s in stale) _serverHashes.Remove(s);
            _localHashes.Clear();
            _tooFarSeen = TooFarAhead;

            Match.LoadState(snapshot);
            ConfirmedSteps = step;
            if (NewestReceived < step - 1) NewestReceived = step - 1;
            Resyncs++;
            if (Present <= step) Present = step;
            else
            {
                for (int s = step; s < Present; s++)
                {
                    if (!CanSimulate(s))
                    {
                        Present = s;                                                    // the corrected past reaches a held break
                        break;
                    }

                    Simulate(s);
                    ResimulatedSteps++;
                }
            }

            MoveConfirmedEdge();
            return true;
        }

        // The relay has delivered its last ordered confirmation. Drain only confirmed steps,
        // then discard any local prediction by taking the snapshot before that prediction.
        internal State CaptureConfirmed()
        {
            while (_confirmed.ContainsKey(Present) && TryAdvance()) { }
            return new State(ConfirmedSteps, Present == ConfirmedSteps
                ? Match.SaveState() : _slots[Mod(ConfirmedSteps)].Snapshot.Span);
        }

        /// <summary>Simulates step <see cref="Present"/>; false (nothing happens) while the window is full.</summary>
        public bool TryAdvance() => TryAdvance(null);

        /// <summary>Reads the pad only when this forward step can use a new local input.
        /// The callback receives the target step including input delay. A full window, a held
        /// break, a spectator, a lowered delay or an already authoritative slot consume nothing.</summary>
        public bool TryAdvance(Func<int, byte>? sample)
        {
            if (Present - ConfirmedSteps >= Window + Delay && !_confirmed.ContainsKey(Present)) return false;
            if (!CanSimulate(Present)) return false;
            int target = Present + Delay;
            if (sample != null && Human != 0 && _ownStep[Mod(target)] != target && !_confirmed.ContainsKey(target))
                AddLocalInput(sample(target));
            Simulate(Present);
            Present++;
            MoveConfirmedEdge();
            return true;
        }

        private void AddConfirmed(int step, ConfirmedStep confirmed)
        {
            if (step < ConfirmedSteps || _confirmed.ContainsKey(step)) return;
            if (step >= ConfirmedSteps + Ring)
            {
                TooFarAhead++;                                                          // a stalled client: resync (E5.j)
                return;
            }

            _confirmed[step] = confirmed;
            if (step > NewestReceived)
            {
                NewestReceived = step;
                confirmed.Inputs.CopyTo(_latest);
            }
        }

        // Rolls back to the first simulated step that differs from its confirmation, then moves the confirmed edge.
        private void Reconcile()
        {
            for (int step = ConfirmedSteps; step < Present; step++)
            {
                if (!_confirmed.TryGetValue(step, out ConfirmedStep? c)) continue;
                Slot slot = _slots[Mod(step)];
                if (slot.UsedConfirmed) continue;
                if (c.Commands.Count == 0 && c.Inputs.SequenceEqual(slot.Used)) continue;

                Match.LoadState(slot.Snapshot.Span);
                Rollbacks++;
                for (int s = step; s < Present; s++)
                {
                    if (!CanSimulate(s))
                    {
                        Present = s;                                                    // the corrected past reaches a held break
                        break;
                    }

                    Simulate(s);
                    ResimulatedSteps++;
                }

                break;
            }

            MoveConfirmedEdge();
        }

        // The confirmed edge moves over steps simulated with their confirmation (or equal to it).
        private void MoveConfirmedEdge()
        {
            while (ConfirmedSteps < Present && _confirmed.TryGetValue(ConfirmedSteps, out ConfirmedStep? c))
            {
                Slot slot = _slots[Mod(ConfirmedSteps)];
                if (!slot.UsedConfirmed && (c.Commands.Count != 0 || !c.Inputs.SequenceEqual(slot.Used))) break;
                int step = ConfirmedSteps++;
                _confirmed.Remove(step);
                _past[Mod(step)] = c;
                _pastStep[Mod(step)] = step;
                slot.Snapshot = default;
                _localHashes[step] = slot.HashAfter;
                StepConfirmed?.Invoke(step, slot.HashAfter);
                CompareHash(step);
                _localHashes.Remove(step - Ring);                                       // no server hash will come for these
                _serverHashes.Remove(step - Ring);
            }
        }

        /// <summary>A held half break (NETPLAY.md §6) waits for the server's EndBreak: no step runs past it on a prediction.</summary>
        public bool InHeldBreak => Match.HeldBreak && !_confirmed.ContainsKey(Present);

        private bool CanSimulate(int step) => !Match.HeldBreak || _confirmed.ContainsKey(step);

        private void Simulate(int step)
        {
            Slot slot = _slots[Mod(step)];
            slot.Step = step;
            if (_confirmed.TryGetValue(step, out ConfirmedStep? c))
            {
                c.Inputs.CopyTo(_inputs);
                slot.UsedConfirmed = true;
            }
            else
            {
                _latest.CopyTo(_inputs, 0);
                if (Human != 0)
                {
                    int at = Mod(step);
                    _inputs[Human - 1] = _ownStep[at] == step ? _own[at] : _latest[Human - 1];
                }

                slot.UsedConfirmed = false;
            }

            _inputs.CopyTo(slot.Used, 0);
            if (c != null && c.Commands.Count != 0)
            {
                // Rollback must undo the commands. The picture needs the state after they ran.
                slot.Snapshot = Match.SaveState();
                foreach (Command command in c.Commands) Match.Apply(command);
                Match.Step(_inputs);
            }
            else slot.Snapshot = Match.SaveAndStep(_inputs);
            slot.HashAfter = Match.Hash();
        }

        private void CompareHash(int step)
        {
            if (!_serverHashes.TryGetValue(step, out ulong server) || !_localHashes.TryGetValue(step, out ulong local)) return;
            _serverHashes.Remove(step);
            _localHashes.Remove(step);
            if (server != local) Desync?.Invoke(step, local, server);
        }

        private static int Mod(int step) => (int)((uint)step % Ring);
    }
}
