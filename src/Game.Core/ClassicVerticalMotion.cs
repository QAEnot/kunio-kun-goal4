using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Literal state transitions that set up or stop vertical (Z) motion of one
    /// object, using the Classic 2 KiB RAM layout:
    /// <list type="bullet">
    /// <item><c>06:9B34</c> (file 0x19B44) — <see cref="Stop"/>;</item>
    /// <item><c>06:9B60</c> (file 0x19B70) — <see cref="Launch"/>;</item>
    /// <item><c>06:9B5D</c> (file 0x19B6D) — <see cref="LaunchWithSharedProfile"/>.</item>
    /// </list>
    /// The public contract is RAM state. On return the original also leaves
    /// registers that callers might read; they are documented per method and
    /// verified by the differential tests, but not returned by these methods.
    /// </summary>
    public static class ClassicVerticalMotion
    {
        /// <summary>Shared launch-profile byte read by the 06:9B5D entry (score screen path).</summary>
        public const int SharedProfileAddress = ClassicImage.ProfileAddress;

        /// <summary>Highest object index accepted (objects 0..18: players, keepers, ball, weather, markers).</summary>
        public const int MaxObjectIndex = 0x12;

        /// <summary>
        /// Profiles referenced by the original callers: 0..11 (12 velocity words).
        /// Other values are still handled literally: the original reads the bytes
        /// that follow the table, and so does this implementation.
        /// </summary>
        public const int ProfileCount = 12;

        private static readonly ClassicRomAddress VelocityTable = ClassicRomAddress.Source(6, 0x9B7B);
        private static readonly ClassicRomAddress GravityWord = ClassicRomAddress.Source(6, 0x9B93);

        /// <summary>
        /// 06:9B34: clears gravity, Z velocity and Y velocity. X velocity is
        /// intentionally left unchanged, as in the original.
        /// Registers on return: A = 0.
        /// </summary>
        public static void Stop(Span<byte> ram, int objectIndex)
        {
            var cpu = ClassicImage.From(ram);
            int x = Validate(ram, objectIndex);
            cpu.Slot(x).GravityHigh = 0;
            cpu.Slot(x).GravityLow = 0;
            cpu.Slot(x).VelocityZHigh = 0;
            cpu.Slot(x).VelocityZLow = 0;
            cpu.Slot(x).VelocityYHigh = 0;
            cpu.Slot(x).VelocityYLow = 0;
        }

        /// <summary>
        /// 06:9B60: Z velocity = word <paramref name="profile"/> of the table at
        /// 06:9B7B; gravity = the single word at 06:9B93. The table index is
        /// <c>(profile * 2) mod 256</c> (ASL/TAY), so profiles 128..255 alias 0..127.
        /// Registers on return: A = high byte of the gravity word,
        /// Y = (profile * 2) mod 256, carry = bit 7 of <paramref name="profile"/>.
        /// </summary>
        public static void Launch(Span<byte> ram, int objectIndex, byte profile, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int x = Validate(ram, objectIndex);
            int y = (profile << 1) & 0xFF;
            ClassicRomAddress entry = VelocityTable.Offset(y);
            cpu.Slot(x).VelocityZLow = rom.ReadByte(entry);
            cpu.Slot(x).VelocityZHigh = rom.ReadByte(entry.Offset(1));
            cpu.Slot(x).GravityLow = rom.ReadByte(GravityWord);
            cpu.Slot(x).GravityHigh = rom.ReadByte(GravityWord.Offset(1));
        }

        /// <summary>
        /// 06:9B5D: <see cref="Launch"/> with the profile taken from RAM $0493.
        /// Static writers of $0493 (02:B293/B29A/B2A1) store 0, 2, 3, 4, 7 or 10.
        /// </summary>
        public static void LaunchWithSharedProfile(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            Validate(ram, objectIndex);
            Launch(ram, objectIndex, cpu.Profile, rom);
        }

        private static int Validate(Span<byte> ram, int objectIndex)
        {
            if (ram.Length != 0x800)
                throw new ArgumentException("Classic CPU RAM must contain 2048 bytes.", nameof(ram));
            if ((uint)objectIndex > MaxObjectIndex)
                throw new ArgumentOutOfRangeException(nameof(objectIndex));
            return objectIndex;
        }
    }
}
