namespace Kunio.Game.Audio
{
    /// <summary>Constant tables of the 2A03 APU, as given on the NESdev wiki.</summary>
    internal static class ApuTables
    {
        /// <summary>NTSC CPU clock in Hz ("CPU", NESdev wiki: 21.477272 MHz / 12).</summary>
        public const int CpuClock = 1_789_773;

        /// <summary>"APU Length Counter": length-load index (bits 7-3 of $4003/$4007/$400B/$400F) to count.</summary>
        public static readonly byte[] Length =
        {
            10, 254, 20, 2, 40, 4, 80, 6, 160, 8, 60, 10, 14, 12, 26, 14,
            12, 16, 24, 18, 48, 20, 96, 22, 192, 24, 72, 26, 16, 28, 32, 30,
        };

        /// <summary>"APU Pulse": the four 8-step duty sequences (12.5 %, 25 %, 50 %, 25 % negated).</summary>
        public static readonly byte[][] Duty =
        {
            new byte[] { 0, 1, 0, 0, 0, 0, 0, 0 },
            new byte[] { 0, 1, 1, 0, 0, 0, 0, 0 },
            new byte[] { 0, 1, 1, 1, 1, 0, 0, 0 },
            new byte[] { 1, 0, 0, 1, 1, 1, 1, 1 },
        };
    }
}
