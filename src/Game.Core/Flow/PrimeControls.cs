using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>Borrow the free pad records for one Prime step. The same mapping is used to
    /// produce the inputs and to consume them on every peer. At the step boundary the public
    /// line-up contains real humans only, while gesture history remains in the normal snapshot.</summary>
    public readonly struct PrimeControls : IDisposable
    {
        private readonly HumanControl? _humans;
        private readonly int _borrowed;

        public static PrimeControls ForStep(MatchRules? rules, ReadOnlySpan<byte> ram, HumanControl? humans) =>
            rules is { UsesPrime: true } && humans != null
                ? new PrimeControls(humans, rules.HostTeam, rules.PrimeTeams, (ram[0x57] & 0x20) != 0) : default;

        internal PrimeControls(HumanControl humans, int hostTeam, int primeTeams, bool shootout = false)
        {
            _humans = humans;
            _borrowed = 0;
            for (int side = 0; side < 2; side++)
            {
                // Penalties.Extended cycles through human numbers and gives the captain
                // a keeper without its own pad. Preserve both rules on every mixed side.
                if (shootout && HumanWindow.Captain(humans, side) != 0) continue;
                int team = side ^ hostTeam;
                if ((primeTeams & (1 << team)) == 0) continue;
                int next = 1 + team;
                // A CPU side takes its sixth kick with the keeper (second pad in open play).
                for (int i = 0; i < TeamLineup.Positions; i++)
                {
                    int position = shootout ? i : TeamLineup.PadPosition(i);
                    byte obj = (byte)(side + 2 * position);
                    if (humans.HumanOf(obj) != 0) continue;
                    while (next <= HumanControl.Humans && humans.Object(next) != HumanControl.None) next += 2;
                    if (next > HumanControl.Humans) break;
                    humans.SetObject(next, obj);
                    _borrowed |= 1 << next;
                    next += 2;
                }
            }
            humans.PrimeMask |= _borrowed;
        }

        public void Dispose()
        {
            if (_borrowed == 0) return;
            for (int h = 1; h <= HumanControl.Humans; h++)
                if ((_borrowed & (1 << h)) != 0) _humans!.SetObject(h, HumanControl.None);
            _humans!.PrimeMask &= ~_borrowed;
        }
    }
}
