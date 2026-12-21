using System;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Net.Messages
{
    public enum CareerAction : byte { Enter, Leave, Previous, Next }

    // Only the server creates standings. The history lets a successor host replay the same draw.
    public sealed class CareerState
    {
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
        }

        internal static CareerState Read(ref SpanReader r)
        {
            int wins = r.U8(), points = r.U8(), round = r.U8() - 1;
            var end = (CareerEnd)r.U8();
            int rival = r.U8(), meetings = r.U8(), award = r.U8(), flags = r.U8();
            if (flags > 3) throw new FormatException("Invalid career flags.");
            return new CareerState(wins, points, round, end, rival, meetings, award,
                (flags & 1) != 0, (flags & 2) != 0, r.Bytes(r.U8() * 4).ToArray());
        }
    }
}
