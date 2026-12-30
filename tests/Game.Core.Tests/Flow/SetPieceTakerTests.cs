using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Kunio.Nes.Oracle.T358;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class SetPieceTakerTests
{
    [SkippableFact]
    public void SearchMatchesTheT358RoutineForBothSidesAndAllControlMasks()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Private T358 reference required.");
        var machine = new T358Machine(File.ReadAllBytes(path));
        machine.Write(0x8000, 7);
        machine.Write(0x8001, 3);
        var ram = new byte[ClassicMatch.StateSize];
        void Set(int address, byte value) => machine.Poke(address, ram[address] = value);
        for (byte primary = 2; primary < 10; primary++)
        for (byte reverse = 0; reverse < 2; reverse++)
        for (int mask = 0; mask < 32; mask++)
        {
            Set(0x5F, reverse);
            for (int position = 0; position < 5; position++)
                Set(0x650 + (primary & 1) + 2 * position, (byte)((mask >> position & 1) << 7));
            var cpu = machine.Cpu;
            cpu.X = primary;
            cpu.PC = 0xBC20;
            cpu.S = 0xFD;
            cpu.P = Cpu6502.FlagI | Cpu6502.FlagU;
            machine.Poke(0x1FE, 0xFE);
            machine.Poke(0x1FF, 0x5F);
            for (int i = 0; i < 128 && cpu.PC != 0x5FFF; i++) cpu.Step();
            Assert.Equal(0x5FFF, cpu.PC);
            Assert.Equal(machine.Ram[0x4D6], HumanSetPiece.SelectTaker(ram, primary, HumanControl.None));
        }
    }

    [SkippableFact]
    public void FullHumanLineupsResumeWithBothNonDefaultCaptainsStillInControl()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        byte[] roster = { 0, 1, 2, 3, 4, 5 };
        var config = new MatchConfig(6, 6,
            lineup0: new TeamLineup(Formation.F212, roster, new byte[] { 1, 3, 5, 7, 9, 11 }, 3),
            lineup1: new TeamLineup(Formation.F212, roster, new byte[] { 2, 4, 6, 8, 10, 12 }, 4));
        var match = MatchStarter.Start(config, rom, 0x6E).Match(rom, new MatchRules(config));
        var pads = new byte[12];
        var random = new Random(0x6E);
        int completed = 0, entered = -1;
        for (int step = 0; step < 30000 && !match.Over; step++)
        {
            if (step % 4 == 0)
                for (int i = 0; i < pads.Length; i++) pads[i] = (byte)(random.Next(256) & 0xCF);
            match.Step(pads);
            if (match.Ram[0x59] == 6)
            {
                if (entered < 0) entered = step;
                Assert.True(step - entered < 600);
                Assert.True(match.Ram[0x650 + 2] < 0x80 && match.Ram[0x650 + 3] < 0x80);
                Assert.DoesNotContain((int)match.Ram[0x4D6], new[] { 2, 3 });
            }
            else if (entered >= 0)
            {
                for (int obj = 0; obj < 10; obj++) Assert.True(match.Ram[0x650 + obj] < 0x80);
                completed++;
                entered = -1;
            }
        }
        Assert.True(completed > 0);
        Assert.Equal(-1, entered);
    }

    [SkippableFact]
    public void BothTouchlinesAndCornersKeepTheMovedCaptainAvailableAndReportTheActualTaker()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        foreach (byte script in new byte[] { 0x44, 0x48 })
        for (int quadrant = 0; quadrant < 4; quadrant++)
        for (int side = 0; side < 2; side++)
        foreach (bool full in new[] { false, true })
        {
            var ram = new byte[ClassicMatch.StateSize];
            ram[0x5C] = script;
            ram[0x333] = (byte)(quadrant & 2);
            ram[0x36C] = (byte)(quadrant & 1);
            ram[0x4D6] = (byte)(side ^ 1);
            var baseline = ram.ToArray();
            ClassicFieldEvents.SetPieceSetup(baseline, rom);
            int primary = baseline[0x4D6];
            var humans = new HumanControl();
            for (int obj = side; obj < 12; obj += 2)
                if (full || obj == primary) humans.SetObject(obj + 1, (byte)obj);
            humans.SetCaptain(side, (byte)(primary + 1));
            HumanSetup.Apply(ram, humans);
            var state = new ClassicStepState { Rules = new MatchRules(new MatchConfig()),
                Humans = humans, Facts = new List<MatchFact>() };
            using var scope = ClassicStepState.Enter(state);
            ClassicFieldEvents.Run(ram, rom);
            int taker = ram[0x4D6];
            var fact = Assert.Single(state.Facts);
            Assert.Equal(taker, fact.Player);
            Assert.Equal(side, taker & 1);
            Assert.Equal(side ^ 1, ram[0x68B]);
            Assert.Equal(baseline[0x517..0x51B], ram[0x517..0x51B]);
            if (primary >= 10)
            {
                Assert.Equal(MatchAction.GoalKick, fact.Action);
                Assert.Equal(primary, taker);
                continue;
            }
            Assert.Equal(script == 0x44 ? MatchAction.ThrowIn : MatchAction.Corner, fact.Action);
            Assert.InRange(taker, 2, 9);
            Assert.NotEqual(primary, taker);
            Assert.True(ram[0x650 + primary] < 0x80);
            Assert.True(ram[0x650 + taker] >= 0x80);
            HumanSetPiece.GiveBack(ram, humans);
            Assert.Equal(full, ram[0x650 + taker] < 0x80);
        }
    }
}
