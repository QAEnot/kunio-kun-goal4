using System;

namespace Kunio.Game.Core.Flow
{
    // MatchConfig still references six starting positions. Their actual roster numbers
    // and all twelve condition bytes travel separately, as in ClassicCareer.StartHalf.
    public sealed class JapanSquad
    {
        public const int Size = 6 + 12 + 2;
        private readonly byte[] _data;
        public ReadOnlySpan<byte> Data => _data;

        public JapanSquad(ReadOnlySpan<byte> data)
        {
            if (data.Length != Size || data[19] > 4) throw new ArgumentException("Invalid Japan squad.");
            int seen = 0;
            for (int i = 0; i < 6; i++)
            {
                if (data[i] >= 12 || (seen & (1 << data[i])) != 0) throw new ArgumentException("Invalid roster.");
                seen |= 1 << data[i];
            }
            for (int shift = 0; shift < 8; shift += 2)
                if (((data[18] >> shift) & 3) == 3) throw new ArgumentException("Invalid plan.");
            _data = data.ToArray();
        }

        public static JapanSquad From(CareerSave save, int round)
        {
            var data = new byte[Size];
            save.Order.AsSpan(0, 6).CopyTo(data);
            save.Mood.CopyTo(data, 6);
            data[18] = save.Plan!.Value;
            data[19] = (byte)(round + 1);
            return new JapanSquad(data);
        }

        public void Lineup(Span<byte> ram, ReadOnlySpan<byte> characters)
        {
            var team = new ClassicTeamEditor(ram, 0);
            for (int i = 0; i < TeamLineup.Positions; i++) team.SetRosterIndex(i, _data[characters[i]]);
        }

        internal void Apply(Span<byte> ram, ReadOnlySpan<byte> characters)
        {
            var cpu = ClassicImage.From(ram);
            Lineup(ram, characters);
            _data.AsSpan(6, 12).CopyTo(ClassicImage.From(ram).Conditions);
            new ClassicTeamEditor(ram, 0).SetTactics(_data[18]);
            if (_data[19] != 0) cpu.CupRound = (byte)(_data[19] - 1);
        }
    }
}
