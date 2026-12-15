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
/// E25.u (seed 7, teams 3/5, wide view): the goal at step 1149; the field is built again (07:E3D9) at step 1195 only. Three steps drawn
/// on wrong pads around it change nothing (the upload does not depend on the pads), but skipping them leaves 124-160 field tiles and
/// 1767 VRAM bytes of the stadium screen 400 steps later (the developer's screenshot); running them quietly
/// (<see cref="ClassicPresentation.Quiet"/>) leaves the picture as the true run's.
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

        Run Draw(int end, Func<int, bool> skip, Func<int, byte[]?> wrong, bool quiet = false)
        {
            var r = new Run(rom, chr, config, before[0]);
            for (int s = 0; s < end; s++)
            {
                if (skip(s) && !quiet) continue;
                ClassicMatch.LoadSnapshot(before[s], r.Ram, r.P.StepState);         // as PpuFrameSource.LoadSnapshot
                r.P.Quiet = skip(s);                                                // E25.u: NetMatchRunner's undrawn steps
                r.P.Step(r.Ram, rom, wrong(s) ?? pads[s], null);
                r.P.Quiet = false;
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
        // The reference, and the steps after the goal at which the field layer is built again (the full upload 07:E3D9).
        var reference = new Run(rom, chr, config, before[0]);
        var loads = new List<int>();
        for (int s = 0; s < end; s++)
        {
            int version = reference.P.Field!.Version;
            ClassicMatch.LoadSnapshot(before[s], reference.Ram, reference.P.StepState);
            reference.P.Step(reference.Ram, rom, pads[s], null);
            if (s >= g && reference.P.Field.Version != version) loads.Add(s);
        }
        int offMap = 0;
        for (int row = 0; row < FieldLayer.Rows; row++)
            for (int col = 0; col < FieldLayer.Columns; col++)
                if (reference.P.Field!.Tile(col, row) != reference.P.Field!.MapTile(col, row)) offMap++;
        output.WriteLine($"reference {After} steps after the goal at {g}: field built again at {string.Join(", ", loads)}; {offMap} tiles off the map");

        int badWrong = 0, badSkip = 0, badQuiet = 0, tried = 0;
        foreach (int load in loads)
            for (int k = load - Depth + 1; k <= load; k++)
            {
                tried++;
                int kk = k;
                Run wrong = Draw(end, _ => false, s => s >= kk && s < kk + Depth ? new byte[] { (byte)(pads[s][0] ^ 0xC9), (byte)(pads[s][1] ^ 0x36), 0, 0 } : null);
                Run skipped = Draw(end, s => s >= kk && s < kk + Depth, _ => null);
                Run quiet = Draw(end, s => s >= kk && s < kk + Depth, _ => null, quiet: true);
                int tw = Differences(reference, wrong, out int vw), ts = Differences(reference, skipped, out int vs);
                int tq = Differences(reference, quiet, out int vq);
                if (tw + vw > 0) badWrong++;
                if (ts + vs > 0) badSkip++;
                if (tq + vq > 0) badQuiet++;
                output.WriteLine($"steps {k}..{k + Depth - 1} (load at {load}): mispredicted {tw} tiles / {vw} VRAM bytes, skipped {ts} / {vs}, run quietly {tq} / {vq}");
            }
        output.WriteLine($"{tried} redraw points: {badWrong} differ after a mispredicted redraw, {badSkip} after skipped steps, {badQuiet} after quiet steps");
        Assert.NotEmpty(loads);
        Assert.Equal(0, badQuiet);                                                              // E25.u: the fix
        Assert.Equal(tried, badSkip);                                                           // the bug it fixes
    }
}
