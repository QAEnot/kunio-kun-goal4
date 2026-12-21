using System;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Net.Messages
{
    public enum CareerAction : byte { Enter, Leave, Previous, Next, Position, Accept, Decline, Talk, Give, Call, Swap, Tactics, New, Load, Favorite }

    // Only the server creates standings. The history lets a successor host replay the same draw.
    public sealed class CareerState
    {
        public byte OfferedBy { get; internal set; }
        public byte OfferedTo { get; internal set; }
        public byte OfferPosition { get; internal set; }
        public bool BreakOpen { get; internal set; }
        public ReadOnlyMemory<byte> Checkpoint { get; internal set; }
        public CareerEvent[] Events { get; internal set; } = Array.Empty<CareerEvent>();
        public int Wins { get; }
        public int Points { get; }
        public int Round { get; }
        public CareerEnd End { get; }
        public int Rival { get; }
        public int Meetings { get; }
        public int Award { get; }
        public bool SaveFailed { get; }
        public bool Persistent { get; }
        internal byte[] History { get; }
        public int Games => History.Length / 4;
        public int LastGoals => Games == 0 ? 0 : History[History.Length - 3];
        public int LastAgainst => Games == 0 ? 0 : History[History.Length - 2];

        internal CareerState(int wins, int points, int round, CareerEnd end, int rival, int meetings, int award,
            bool saveFailed, bool persistent, byte[] history)
        {
            if ((uint)(round + 1) > 4 || (uint)end > (uint)CareerEnd.MissedQualification ||
                (uint)rival >= MatchConfig.TeamCount || meetings > ClassicCareer.MaxMeetings ||
                history.Length % 4 != 0 || history.Length > 40 * 4)
                throw new FormatException("Invalid career state.");
            Wins = wins;
            Points = points;
            Round = round;
            End = end;
            Rival = rival;
            Meetings = meetings;
            Award = award;
            SaveFailed = saveFailed;
            Persistent = persistent;
            History = history;
        }

        internal void Write(ref SpanWriter w)
        {
            w.U8((byte)Wins);
            w.U8((byte)Points);
            w.U8((byte)(Round + 1));
            w.U8((byte)End);
            w.U8((byte)Rival);
            w.U8((byte)Meetings);
            w.U8((byte)Award);
            w.U8((byte)((SaveFailed ? 1 : 0) | (Persistent ? 2 : 0)));
            w.U8((byte)Games);
            w.Bytes(History);
            w.U8(OfferedBy);
            w.U8(OfferedTo);
            w.U8(OfferPosition);
            w.U8((byte)(BreakOpen ? 1 : 0));
            w.U16((ushort)Checkpoint.Length);
            w.Bytes(Checkpoint.Span);
            w.U8((byte)Events.Length);
            foreach (var e in Events)
            {
                w.U8(e.Actor);
                w.String(e.Name);
                w.U8((byte)e.Action);
                w.U8(e.A);
                w.U8(e.B);
                w.U8(e.Question);
                w.U8(e.Reply);
            }
        }

        internal static CareerState Read(ref SpanReader r)
        {
            int wins = r.U8(), points = r.U8(), round = r.U8() - 1;
            var end = (CareerEnd)r.U8();
            int rival = r.U8(), meetings = r.U8(), award = r.U8(), flags = r.U8();
            if (flags > 3) throw new FormatException("Invalid career flags.");
            var state = new CareerState(wins, points, round, end, rival, meetings, award,
                (flags & 1) != 0, (flags & 2) != 0, r.Bytes(r.U8() * 4).ToArray());
            state.OfferedBy = r.U8();
            state.OfferedTo = r.U8();
            state.OfferPosition = r.U8();
            state.BreakOpen = r.U8() != 0;
            int size = r.U16();
            if (size > CareerBook.Limit || state.OfferPosition >= 6) throw new FormatException("Invalid checkpoint.");
            state.Checkpoint = r.Bytes(size).ToArray();
            int n = r.U8();
            if (n > 8) throw new FormatException("Invalid journal.");
            state.Events = new CareerEvent[n];
            for (int i = 0; i < n; i++)
                state.Events[i] = new CareerEvent(r.U8(), r.String(), (CareerAction)r.U8(), r.U8(), r.U8(), r.U8(), r.U8());
            return state;
        }
    }
}
