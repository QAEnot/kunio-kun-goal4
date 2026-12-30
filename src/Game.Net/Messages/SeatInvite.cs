namespace Kunio.Game.Net.Messages
{
    /// <summary>A captain's invitation to a vacant position on their logical team.</summary>
    public readonly struct SeatInvite
    {
        internal SeatInvite(int captain, int guest, int team, int position, bool accepted)
        {
            Captain = captain;
            Guest = guest;
            Team = team;
            Position = position;
            Accepted = accepted;
        }

        public int Captain { get; }
        public int Guest { get; }
        public int Team { get; }
        public int Position { get; }
        public bool Accepted { get; }
    }

    public enum SeatAction : byte { Offer, Accept, Decline }
}
