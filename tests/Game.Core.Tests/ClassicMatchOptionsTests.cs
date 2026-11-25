using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests;

public class ClassicMatchOptionsTests
{
    [Theory]
    [InlineData(-1, 1, 0x81, 1)]
    [InlineData(16, 1, 0x81, 1)]
    [InlineData(0, 16, 0x81, 1)]
    [InlineData(0, 1, 0x00, 1)]
    [InlineData(0, 1, 0xC1, 1)]
    [InlineData(0, 1, 0x88, 1)]
    [InlineData(0, 1, 0x81, 0)]
    [InlineData(0, 1, 0x81, 12)]
    public void InvalidMenuInputsAreRejected(int team0, int team1, byte mode, int humans) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicMatchOptions(team0, team1, mode, humans, 0));

    [SkippableFact]
    public void WeatherBoundsFollowOriginalMenuCursorGraphs()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        // Rows 2..9: field, ground, wetness selection, rain, wind, direction,
        // lightning, tornado. Each cursor graph record has four direction targets.
        int[] maxima = { 3, 2, 3, 4, 4, 2, 3, 3 };
        for (int row = 2; row < 10; row++)
        {
            int pointer = rom.ReadWord(ClassicRomAddress.Source(5, (ushort)(0x94C5 + row * 4 + 2)));
            int maximum = maxima[row - 2];
            var seen = new HashSet<int> { 0 };
            var queue = new Queue<int>(); queue.Enqueue(0);
            while (queue.TryDequeue(out int cursor))
                for (int direction = 0; direction < 4; direction++)
                {
                    int next = rom.ReadByte(ClassicRomAddress.Source(5, (ushort)(pointer + cursor * 4 + direction)));
                    Assert.InRange(next, 0, maximum);
                    if (seen.Add(next)) queue.Enqueue(next);
                }
            Assert.Equal(Enumerable.Range(0, maximum + 1), seen.Order());
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicMatchEnvironment(0, 0, 0x20, 0, 0, 0, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicMatchEnvironment(0, 0, 0, 5, 0, 0, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicMatchEnvironment(0, 0, 0, 0, 0, 3, 0, 0));
    }

    [Fact]
    public void RawZeroSeedIsPreservedAndRejectedByNewMatch()
    {
        var options = new ClassicMatchOptions(0, 15, 0x81, 4, 0);
        Assert.Equal(0, options.Seed);
        var rom = new ClassicPrgRom(new byte[ClassicPrgRom.Size]);
        Assert.Throws<NotSupportedException>(() => ClassicMatch.NewMatch(rom, options));      // $0000 lacks the $25 bits of 07:FDFF..FE04
        Assert.Throws<ArgumentNullException>(() => ClassicMatch.NewMatch(null!, options));
        Assert.Throws<ArgumentNullException>(() => ClassicMatch.NewMatch(rom, null!));
    }
}
