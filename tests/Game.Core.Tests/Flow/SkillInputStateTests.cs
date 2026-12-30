using Kunio.Game.Core.Flow;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class SkillInputStateTests
{
    private const int Player = 11, Pad = 2;
    private readonly byte[] _ram = new byte[ClassicMatch.StateSize];
    private readonly TeamRecord[] _teams = [new(), new()];
    private readonly CustomSkillState _moves = new();
    private readonly ClassicPrgRom _rom;

    public SkillInputStateTests()
    {
        var prg = new byte[ClassicPrgRom.Size];
        prg[ClassicRomAddress.Source(4, 0xB727 + 10).PrgOffset] = 0xB4;
        _rom = new ClassicPrgRom(prg);
        _teams[1].SetCustomSkills([new CustomSkill("Cut", 1 << 4, 0x80, 9, true, false, [new(2, 9, 4)])]);
        _ram[0x59] = 2;
        _ram[0x568 + Pad] = _ram[0x4D6] = Player;
        _ram[0x492] = 0x40;
        _ram[0x532 + Player] = 10; // Second group, character 4.
        _ram[0x459 + Player] = 0x81;
        _ram[0x479 + Player] = 0x20;
        _ram[0x4A3 + Player] = 0x80;
        _ram[4 + Pad] = 0x8A; // Up-left becomes up-forward for a left-facing player.
        _ram[8 + Pad] = 0x80;
    }

    [Fact]
    public void RightSideMatchesRelativeDirectionButQueuesThePhysicalAngle()
    {
        Assert.True(_moves.Route(_ram, Pad, Player, _teams, _rom));

        Assert.Equal(0xFF, _ram[0x479 + Player]);
        Assert.Equal(0xB4, _ram[0x4B0 + Player]);
        Assert.Equal(0, _ram[0x496 + Player]);
        Assert.Equal(0x45, _ram[0x56C + Pad]);
        var cursor = new byte[CustomSkillState.Size];
        _moves.Save(cursor);
        Assert.Equal(0x8A, cursor[12 + Player]); // Keep both facing and the full roster index.
    }

    [Theory]
    [InlineData(0x492, 0)] // Last touch alone does not grant possession.
    [InlineData(0x4D6, 9)] // A teammate holds the ball.
    [InlineData(0x5C, 1)]  // A non-pause flag still blocks custom moves.
    [InlineData(4 + Pad, 0x89)] // Up-right faces away from the requested direction.
    public void BlockedCommandLeavesTheInputForNormalRouting(int address, byte value)
    {
        _ram[address] = value;
        var before = (byte[])_ram.Clone();

        Assert.False(_moves.Route(_ram, Pad, Player, _teams, _rom));
        Assert.False(_moves.Active);
        Assert.Equal(before, _ram);
    }
}
