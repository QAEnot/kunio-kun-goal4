using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>Overrides by logical team and field position. Code zero inherits the shared level.
    /// The controller can move without moving the bot that takes over a vacant position.</summary>
    public readonly struct BotLevels
    {
        private readonly ulong _codes;
        private BotLevels(ulong codes) => _codes = codes;
        public bool Empty => _codes == 0;
        public const int Choices = (int)BotSpeed.R5 + 2;

        private static int Shift(int team, int position)
        {
            if ((uint)team > 1) throw new ArgumentOutOfRangeException(nameof(team));
            if ((uint)position >= TeamLineup.Positions) throw new ArgumentOutOfRangeException(nameof(position));
            return (team * TeamLineup.Positions + position) * 4;
        }

        public byte Code(int team, int position) => (byte)(_codes >> Shift(team, position) & 15);

        internal BotSpeed Resolve(int team, int position, BotSpeed fallback)
        {
            int value = Code(team, position);
            return value == 0 ? fallback : (BotSpeed)(value - 1);
        }

        public BotLevels WithTeam(int team, ReadOnlySpan<byte> codes)
        {
            if (codes.Length != TeamLineup.Positions) throw new ArgumentException("Expected six levels.", nameof(codes));
            ulong bits = _codes;
            for (int p = 0; p < codes.Length; p++)
            {
                if (codes[p] >= Choices) throw new ArgumentOutOfRangeException(nameof(codes));
                int shift = Shift(team, p);
                bits = (bits & ~(15UL << shift)) | ((ulong)codes[p] << shift);
            }
            return new BotLevels(bits);
        }
    }
}
