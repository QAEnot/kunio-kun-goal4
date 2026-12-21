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
            for (int i = 0; i < 6; i++) ram[0x532 + 2 * i] = _data[characters[i]];
        }

        internal void Apply(Span<byte> ram, ReadOnlySpan<byte> characters)
        {
            Lineup(ram, characters);
            _data.AsSpan(6, 12).CopyTo(ram.Slice(0x5D5));
            ram[0x5D3] = _data[18];
            if (_data[19] != 0) ram[0x54A] = (byte)(_data[19] - 1);
        }
    }
}
