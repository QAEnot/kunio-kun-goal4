using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests.Flow;

public class SoloCareerControlTests
{
    private const byte Select = 0x20, Start = 0x10;

    private sealed class Match
    {
        private readonly ClassicPrgRom _rom;
        private readonly ClassicHeadlessHost _host = new();
        public readonly ClassicStepState State;
        public readonly byte[] Ram;

        public Match(int humans = 1, bool playable = true)
        {
            Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
            _rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
            Ram = new ClassicCareer(_rom, 1, humans).StartHalf(0);
            State = new ClassicStepState { PlayableCareer = playable, ClassicCareerGroundPass = playable };
            for (int step = 0; step < 500; step++)
            {
                Step(step % 5 == 0 ? (byte)0x80 : (byte)0);
                if (Ram[0x59] == 2 && Ram[0x5C] == 0 && State.Passes.RestartCall == 0) return;
            }
            Assert.Fail("Career never reached open play.");
        }

        public void Step(byte input = 0)
        {
            _host.Pads[0] = input;
            ClassicMatchStep.Run(Ram, _rom, _host, null, null, State);
        }

        public void AssertSolo(int player)
        {
            Assert.Equal(player, Ram[0x568]);
            Assert.Equal(player == 0 ? 0 : 128, Ram[0x650] & 128);
            Assert.Equal(player == 10 ? 0 : 128, Ram[0x65A] & 128);
            Assert.Equal(Ram[0x65A] & 128, Ram[0x68C]);
        }
    }

    [SkippableFact]
    public void FreshSelectSwitchesBothWaysAndHoldingDoesNotRepeat()
    {
        var match = new Match();
        match.AssertSolo(0);
        match.Step(Select);
        match.AssertSolo(10);
        match.Step(Select);
        match.AssertSolo(10);
        match.Step();
        match.Step(Select);
        match.AssertSolo(0);
    }

    [SkippableFact]
    public void DirectionalInputMovesTheKeeperThenTheCaptain()
    {
        var up = new Match();
        var down = new Match();
        foreach (int player in new[] { 10, 0 })
        {
            up.Step(Select);
            down.Step(Select);
            for (int i = 0; i < 12; i++)
            {
                up.Step(0x08);
                down.Step(0x04);
            }
            up.AssertSolo(player);
            down.AssertSolo(player);
            Assert.True(new ClassicFieldState(up.Ram).Player(player).Y < new ClassicFieldState(down.Ram).Player(player).Y,
                $"Player {player} did not respond to directional input.");
        }
    }

    [SkippableFact]
    public void SelectReturnsFromAnExistingKeeperAssignment()
    {
        var match = new Match();
        match.Ram[0x568] = 10;
        match.Ram[0x650] |= 128;
        match.Ram[0x65A] &= 127;
        match.Ram[0x68C] = 0;
        match.Step(Select);
        match.AssertSolo(0);
    }

    [SkippableFact]
    public void NextKickoffRestoresTheCaptainAndKeeperFlags()
    {
        var match = new Match();
        match.Step(Select);
        match.AssertSolo(10);
        match.Ram[0x59] = 0;
        match.Step();
        Assert.Equal(1, match.Ram[0x59]);
        match.AssertSolo(0);
    }

    [SkippableTheory]
    [InlineData(0x20, 0)] // shootout
    [InlineData(0, 1)]    // centre kick
    [InlineData(0, 0x40)] // whistle
    public void ScriptedPlayKeepsItsAssignment(int mode, int phase)
    {
        var match = new Match();
        match.Ram[0x57] |= (byte)mode;
        match.Ram[0x5C] = (byte)phase;
        using var scope = ClassicStepState.Enter(match.State);
        ClassicPadPoll.Poll(match.Ram, new byte[] { Select, 0, 0, 0 });
        SoloCareerControl.Poll(match.Ram);
        match.AssertSolo(0);
    }

    [SkippableFact]
    public void PausedSelectIsNotReplayedOnResume()
    {
        var match = new Match();
        match.Step(Start);
        Assert.True(match.State.FieldPaused(match.Ram));
        match.Step(Select);
        match.Step(Start | Select);
        Assert.False(match.State.FieldPaused(match.Ram));
        match.AssertSolo(0);
    }

    [SkippableFact]
    public void CoopKeepsBothAssignments()
    {
        var match = new Match(2);
        match.Step(Select);
        Assert.Equal(0, match.Ram[0x568]);
        Assert.Equal(10, match.Ram[0x569]);
        Assert.Equal(0, (match.Ram[0x650] | match.Ram[0x65A] | match.Ram[0x68C]) & 128);
    }

    [SkippableFact]
    public void ReferenceCareerKeepsItsCaptain()
    {
        var match = new Match(playable: false);
        match.Step(Select);
        match.AssertSolo(0);
    }
}
