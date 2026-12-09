namespace Kunio.Game.Net.Server.Health
{
    /// <summary>A human's health during a match (NETPLAY.md §10, developer 2026-12-09), sent in Players flags bits 1-2.</summary>
    public enum HealthState : byte
    {
        Active = 0,

        /// <summary>Packets arrive but neither inputs nor the client's step have moved for <see cref="PlayerHealth.StallMs"/>.</summary>
        Stalled = 1,

        /// <summary>No button change for <see cref="PlayerHealth.AwayMs"/> of play, or the player said so.</summary>
        Away = 2,

        /// <summary>No packet for <see cref="PlayerHealth.DisconnectMs"/>, or the connection dropped.</summary>
        Disconnected = 3,
    }

    /// <summary>
    /// The health of one human number during a match (E5.p), fed by the server with what it receives anyway: every packet, the Input
    /// steps with their pads and the client's step in Ping. <see cref="Update"/> gives the state; the server hands the position to the AI
    /// when the state leaves <see cref="HealthState.Active"/> and gives it back when it returns.
    /// </summary>
    public sealed class PlayerHealth
    {
        public const int StallMs = 1_000;
        public const int AwayMs = 60_000;
        public const int DisconnectMs = 5_000;

        private long _lastPacket;
        private long _lastProgress;
        private long _lastUpdate;
        private long _idleMs;
        private int _newestInput = -1;
        private int _newestClientStep = -1;
        private byte _pad;
        private bool _awayRequested;
        private bool _gone;

        /// <param name="nowMs">The start: nothing counts as missing before it (the match's step 0 due time).</param>
        public PlayerHealth(long nowMs)
        {
            _lastPacket = _lastProgress = _lastUpdate = nowMs;
        }

        public HealthState State { get; private set; }

        /// <summary>Any packet from the human's peer.</summary>
        public void OnPacket(long nowMs)
        {
            if (nowMs > _lastPacket) _lastPacket = nowMs;
        }

        /// <summary>The pad of an input step; only steps newer than any seen count (Input repeats the unconfirmed ones).</summary>
        public void OnInput(long nowMs, int step, byte pad)
        {
            if (step <= _newestInput) return;
            _newestInput = step;
            if (nowMs > _lastProgress) _lastProgress = nowMs;                          // never before the start (step 0 due)
            if (pad == _pad) return;
            _pad = pad;
            _idleMs = 0;
            _awayRequested = false;
        }

        /// <summary>The client's present step from its Ping.</summary>
        public void OnClientStep(long nowMs, int step)
        {
            if (step <= _newestClientStep) return;
            _newestClientStep = step;
            if (nowMs > _lastProgress) _lastProgress = nowMs;
        }

        /// <summary>The player asked to be away: the AI plays until a button changes.</summary>
        public void RequestAway() => _awayRequested = true;

        /// <summary>The connection dropped: disconnected until the slot is taken again (E5.k).</summary>
        public void Drop() => _gone = true;

        /// <summary>The state now. <paramref name="running"/>: the server issues steps (not a held break; while it does not, nothing
        /// counts as stalled). <paramref name="inPlay"/>: running and not paused (only then idle time counts towards away).</summary>
        public HealthState Update(long nowMs, bool running, bool inPlay)
        {
            long elapsed = nowMs - _lastUpdate;
            _lastUpdate = nowMs;
            if (!running) _lastProgress = nowMs;
            if (inPlay && elapsed > 0) _idleMs += elapsed;
            if (_gone || nowMs - _lastPacket >= DisconnectMs) State = HealthState.Disconnected;
            else if (nowMs - _lastProgress >= StallMs) State = HealthState.Stalled;
            else if (_awayRequested || _idleMs >= AwayMs) State = HealthState.Away;
            else State = HealthState.Active;
            return State;
        }
    }
}
