using System;

namespace Kunio.Game.Core
{
    /// <summary>Live match clock and score, indexed by field side. Network team order belongs to the caller.</summary>
    public readonly ref struct ClassicScoreboard
    {
        private readonly ReadOnlySpan<byte> _ram;
        public ClassicScoreboard(ReadOnlySpan<byte> ram)
        {
            if (ram.Length < ClassicMatch.StateSize) throw new ArgumentException("Expected a complete CPU image.", nameof(ram));
            _ram = ram;
        }

        public int HalfIndex => _ram[ClassicLayout.Match.HalfIndex];
        public int Half => HalfIndex + 1;
        public byte LeftBcd => _ram[ClassicLayout.Side.Score];
        public byte RightBcd => _ram[ClassicLayout.Side.Score + 1];
        public bool Tied => LeftBcd == RightBcd;
        public int Goals(int side)
        {
            byte bcd = side switch { 0 => LeftBcd, 1 => RightBcd, _ => throw new ArgumentOutOfRangeException(nameof(side)) };
            return (bcd >> 4) * 10 + (bcd & 15);
        }

        public ClassicClockDigits Regulation => new ClassicClockDigits(_ram.Slice(RegulationOffset, 4));
        public ClassicClockDigits Stoppage => new ClassicClockDigits(_ram.Slice(StoppageOffset, 4));
        // 07:DE83 includes the fraction in LOSS. The simulation tests only whole digits.
        public bool ShowLoss => (_ram[ClassicLayout.Match.Mode] & 0x20) == 0 && Regulation.Expired &&
            (!Stoppage.Expired || Stoppage.Fraction != 0);

        private const int RegulationOffset = ClassicLayout.Match.ClockFraction, StoppageOffset = 0x5C2;
        internal static ClassicClockEditor EditRegulation(Span<byte> ram) => new ClassicClockEditor(ram.Slice(RegulationOffset, 4));
        internal static ClassicClockEditor EditStoppage(Span<byte> ram) => new ClassicClockEditor(ram.Slice(StoppageOffset, 4));
    }

    internal readonly ref struct ClassicClockEditor
    {
        private readonly Span<byte> _digits;
        internal ClassicClockEditor(Span<byte> digits) => _digits = digits;
        internal ref byte Fraction => ref _digits[0];
        internal ref byte Units => ref _digits[1];
        internal ref byte Tens => ref _digits[2];
        internal ref byte Minutes => ref _digits[3];

        // 00:BC9C..BCA7. Training supplies $FF in place of the classic 8.
        internal void ResetForKick(byte units)
        {
            Fraction = 0;
            Tens = 0;
            Minutes = 0;
            Units = units;
        }
    }

    public readonly ref struct ClassicClockDigits
    {
        private readonly ReadOnlySpan<byte> _digits;
        internal ClassicClockDigits(ReadOnlySpan<byte> digits) => _digits = digits;
        public byte Fraction => _digits[0];
        public byte Units => _digits[1];
        public byte Tens => _digits[2];
        public byte Minutes => _digits[3];
        public int Seconds => Minutes * 60 + Tens * 10 + Units;
        public bool Expired => (Minutes | Tens | Units) == 0;
    }
}
