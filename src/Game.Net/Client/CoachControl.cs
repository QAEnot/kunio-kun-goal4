using System;
using static Kunio.Game.Net.Client.CoachField;
using static Kunio.Game.Net.Client.PadBot;

namespace Kunio.Game.Net.Client
{
    public sealed partial class CoachTeam
    {
        private int _escapeCarrier = -1, _holdUntil;

        private int EscapePressure(int p, PitchPoint here, int outlet)
        {
            // Include the second presser and a recovering runner behind the ball.
            int near = 999, second = 999;
            for (int o = 1 - _side; o < 10; o += 2)
            {
                int d = here.Distance(_field[o]);
                if (d < near) { second = near; near = d; }
                else second = Math.Min(second, d);
            }
            if (near > 55 || second > 86) return -1;
            if (p >= Back && (near >= 36 || second > 52)) return -1;
            // With a rival camping on the keeper a long release can break
            // the press. Reserve a jump for a genuine two-player trap.
            if (Pinned && second > 52) return -1;
            if (near < 42 && _carry < 5)
            {
                int flank = here.Y < Centre ? 1 : -1;
                if (Math.Abs(here.Y - Centre) < 70) flank = OpenSide(here, flank);
                _escapeCarrier = p;
                _holdUntil = _step + 9;
                return Choose(p, CoachIntent.Advance, Forward | Vertical(flank) | Tap(p, A | B));
            }
            if (outlet != 0 || here.X < 184 || near < 43 || here.X >= 367) return -1;
            // Estimate the nearest target in each vertical cone, including
            // unavailable players. ClassicPassSetup resolves it at contact.
            int best = 0, choice = 0;
            for (int flank = -1; flank <= 1; flank += 2)
            {
                int target = -1, distance = 172;
                for (int q = 0; q < 6; q++)
                {
                    if (q == p) continue;
                    var mate = At(q);
                    int dy = (mate.Y - here.Y) * flank;
                    if (dy <= 0 || Math.Abs(mate.X - here.X) > dy) continue;
                    int d = here.Distance(mate);
                    if (d >= distance) continue;
                    target = q;
                    distance = d;
                }
                if (target < 0 || target >= Back || distance < 38 || Unavailable(target)) continue;
                var point = At(target);
                int clearance = 88;
                for (int o = 1 - _side; o < 10; o += 2)
                {
                    var defender = _field[o];
                    clearance = Math.Min(clearance, point.Distance(defender));
                    int along = (defender.Y - here.Y) * flank;
                    if (along <= 0 || along >= Math.Abs(point.Y - here.Y)) continue;
                    int line = here.X + (point.X - here.X) * along / Math.Abs(point.Y - here.Y);
                    if (Math.Abs(defender.X - line) <= 21) clearance = 0;
                }
                int value = 2 * clearance - distance / 2 + point.X - here.X;
                if (clearance < 40 || value <= best) continue;
                best = value;
                choice = Vertical(flank);
            }
            return choice == 0 ? -1 : Choose(p, CoachIntent.BuildUp, Kick(p, A, choice));
        }

        private int OpenSide(PitchPoint here, int fallback)
        {
            int high = 999, low = 999;
            var top = new PitchPoint(here.X + 33, here.Y - 32);
            var bottom = new PitchPoint(here.X + 33, here.Y + 32);
            for (int o = 1 - _side; o < 10; o += 2)
            {
                high = Math.Min(high, top.Distance(_field[o]));
                low = Math.Min(low, bottom.Distance(_field[o]));
            }
            if (Math.Min(high, low) > 68 && here.X > 391) return fallback;
            return Math.Abs(high - low) > 12 ? (high > low ? -1 : 1) : fallback;
        }
    }
}
