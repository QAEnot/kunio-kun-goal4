using System;
using System.Collections.Generic;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>
/// E25.t (developer's review 2026-12-15: field tiles garbled after a goal sometimes): the network picture (the client's
/// PpuFrameSource in NetMatchRunner) keeps its own VRAM and field layer and only loads the session's RAM before each drawn step, so a
/// step it draws on a mispredicted input, or a step it skips (at most 4 new steps a frame), leaves the presentation as that run left
/// it. This probe runs a match to its goals and redraws around each goal the way the network picture does.
/// Result (2026-12-15, seed 7, teams 3/5, wide view, no stadium art): the goal at step 1149, 13 redraw points from 10 steps before it
/// to 250 after, 3 steps mispredicted or skipped: VRAM and the field layer equal the true run's 400 steps after the goal, and the true
/// run has no field tile off the map: the hypothesis is rejected for this case.
/// </summary>
public sealed class GoalFieldTilesTests(ITestOutputHelper output)
{
    private const int Steps = 9000, Depth = 3, After = 400;

    private sealed class Run
    {
        public readonly ClassicPresentation P;
        public readonly byte[] Ram;

        public Run(ClassicPrgRom rom, byte[] chr, MatchConfig config, ReadOnlySpan<byte> start)
        {
            P = new ClassicPresentation(chr) { Field = new FieldLayer(), ConsoleFieldLines = false };
            P.StepState.ViewRule = ClassicViewRule.Wide;
            P.StepState.Rules = new MatchRules(config);
            Ram = start.Slice(0, ClassicMatch.StateSize).ToArray();
            P.InterruptsFromState(Ram);
        }
    }

    [SkippableFact]
    public void RedrawsAroundAGoalLeaveTheFieldAsTheTrueRun()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        Skip.If(Environment.GetEnvironmentVariable("KUNIO_SLOW_PROBES") == null, "a 4-minute probe: set KUNIO_SLOW_PROBES=1");
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        byte[] chr = LocalAssets.Rom!.Chr;
        var config = new MatchConfig(humans0: 1, humans1: 1, team0: 3, team1: 5);
        MatchStart start = MatchStarter.Start(config, rom, 7);
        var truth = new ClassicMatch(rom, start.Ram) { Rules = new MatchRules(config) };

        // The true run: pads (random, held 8 steps), the snapshots before each step, the goals.
        var random = new Random(11);
        var pads = new List<byte[]>();
        var before = new List<byte[]>();
        var goals = new List<int>();
        byte[] pad = new byte[4];
        for (int s = 0; s < Steps && !truth.Over; s++)
        {
            if (s % 8 == 0) { pad = new byte[4]; pad[0] = (byte)random.Next(256); pad[1] = (byte)random.Next(256); }
            int score = truth.Ram[0x52E] + truth.Ram[0x52F];
            before.Add(truth.SaveState());
            pads.Add(pad);
            truth.Step(pad);
            if (truth.Ram[0x52E] + truth.Ram[0x52F] != score) goals.Add(s);
        }
        output.WriteLine($"{pads.Count} steps, goals at {string.Join(", ", goals)}");
        Skip.If(goals.Count == 0, "no goal in the run");

        Run Draw(int end, Func<int, bool> skip, Func<int, byte[]?> wrong)
        {
            var r = new Run(rom, chr, config, before[0]);
            for (int s = 0; s < end; s++)
            {
                if (skip(s)) continue;
                ClassicMatch.LoadSnapshot(before[s], r.Ram, r.P.StepState);         // as PpuFrameSource.LoadSnapshot
                r.P.Step(r.Ram, rom, wrong(s) ?? pads[s], null);
            }
            return r;
        }

        int Differences(Run a, Run b, out int vram)
        {
            vram = 0;
            for (int i = 0; i < PpuState.VramSize; i++) if (a.P.State.Vram[i] != b.P.State.Vram[i]) vram++;
            int tiles = 0;
            for (int row = 0; row < FieldLayer.Rows; row++)
                for (int col = 0; col < FieldLayer.Columns; col++)
                    if (a.P.Field!.Tile(col, row) != b.P.Field!.Tile(col, row)) tiles++;
            return tiles;
        }

        int g = goals[0];
        int end = Math.Min(pads.Count, g + After);
        Run reference = Draw(end, _ => false, _ => null);
        int offMap = 0;
        for (int row = 0; row < FieldLayer.Rows; row++)
            for (int col = 0; col < FieldLayer.Columns; col++)
                if (reference.P.Field!.Tile(col, row) != reference.P.Field!.MapTile(col, row)) offMap++;
        output.WriteLine($"reference {After} steps after the goal at {g}: {offMap} field tiles off the map");

        int badWrong = 0, badSkip = 0, tried = 0;
        for (int k = g - 10; k < g + 250 && k + Depth < end; k += 20)
        {
            tried++;
            int kk = k;
            Run wrong = Draw(end, _ => false, s => s >= kk && s < kk + Depth ? new byte[] { (byte)(pads[s][0] ^ 0xC9), (byte)(pads[s][1] ^ 0x36), 0, 0 } : null);
            Run skipped = Draw(end, s => s >= kk && s < kk + Depth, _ => null);
            int tw = Differences(reference, wrong, out int vw), ts = Differences(reference, skipped, out int vs);
            if (tw + vw > 0) badWrong++;
            if (ts + vs > 0) badSkip++;
            if (tw + vw + ts + vs > 0) output.WriteLine($"k = goal{k - g:+#;-#;0}: mispredicted {tw} tiles / {vw} VRAM bytes, skipped {ts} / {vs}");
        }
        output.WriteLine($"{tried} redraw points: {badWrong} differ after a mispredicted redraw, {badSkip} after skipped steps");
    }
}
