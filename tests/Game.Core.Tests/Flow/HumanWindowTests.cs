using System;
using System.Collections.Generic;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E6.c: the 12-pad step through the pad window (research/notes/TWELVE_PLAYERS.md §3.2).</summary>
public sealed class HumanWindowTests(ITestOutputHelper output)
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static ClassicMatch Start(ClassicPrgRom rom, MatchConfig config, ushort seed) =>
        new(rom, MatchStarter.Start(config, rom, seed).Ram) { Rules = new MatchRules(config) };

    /// <summary>The classic line-up as humans 1-4 on objects 0, 1, $0A, $0B: 2000 steps of random pads (with the T358 passes of a match
    /// with rules) leave the same RAM, step by step, as the four-pad path; only the records outside the RAM are extra.</summary>
    [SkippableFact]
    public void ClassicLineupThroughTheWindowIsTheClassicPath()
    {
        ClassicPrgRom rom = Rom();
        var owners = new SortedSet<int>();
        int kickoffs = 0, compared = 0;
        foreach (ushort seed in new ushort[] { 0x6C, 0x1234, 0xBEEF })
        {
            var config = new MatchConfig(2, 2);
            ClassicMatch classic = Start(rom, config, seed), window = Start(rom, config, seed);
            var humans = new HumanControl();
            byte[] objects = { 0x00, 0x01, 0x0A, 0x0B };
            for (int h = 1; h <= 4; h++) humans.SetObject(h, objects[h - 1]);
            window.Humans = humans;

            var random = new Random(seed);
            var pads = new byte[4];
            var twelve = new byte[12];
            for (int s = 0; s < 2000; s++)
            {
                if (s % 6 == 0)
                    for (int p = 0; p < 4; p++) pads[p] = (byte)(random.Next(256) & 0xCF);
                pads.CopyTo(twelve, 0);
                for (int h = 5; h <= 12; h++) twelve[h - 1] = (byte)random.Next(256);   // humans without objects: ignored
                bool kickoff = (classic.Ram[0x5C] & 1) != 0;
                if (kickoff) { owners.Add(classic.Ram[0x4D6]); kickoffs++; }
                classic.Step(pads);
                window.Step(twelve);
                Assert.True(classic.Ram.SequenceEqual(window.Ram), $"seed {seed:X} step {s}: {Diff(classic.Ram, window.Ram)}");
                compared++;
            }

            byte[] head = window.SaveState().AsSpan(0, ClassicMatch.SnapshotSize).ToArray();
            Assert.Equal(classic.SaveState(), Patch(classic.SaveState(), head));
        }

        output.WriteLine($"{compared} steps compared; {kickoffs} kickoff-input steps, owners {string.Join(",", owners)}");
        Assert.True(kickoffs > 0);
        Assert.Subset(new SortedSet<int> { 0, 1 }, owners);                   // design §3.2: the kickoff owner is object 0 or 1
    }

    // The T358 press counters live per human in the window's match, so its pass state differs only there (bytes 0-3 of the pass state).
    private static byte[] Patch(byte[] classic, byte[] window)
    {
        Array.Copy(classic, ClassicMatch.StateSize + 3, window, ClassicMatch.StateSize + 3, 4);
        return window;
    }

    private static string Diff(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        var all = new System.Text.StringBuilder();
        for (int i = 0; i < a.Length; i++)
            if (a[i] != b[i]) all.Append($" ${i:X4} {a[i]:X2}/{b[i]:X2}");
        return all.Length == 0 ? "same" : all.ToString();
    }

    /// <summary>A human on object 4 (a team 0 outfield player, AI in the classic 2 v 2's line-up) holding Right runs right, as the E6.a
    /// probe found with pad 2 moved there: from the first step of play its X gets more than $100 further right within 900 steps.
    /// Human 1 (object 0) kicks off with A.</summary>
    [SkippableFact]
    public void HumanOnAnOutfieldObjectRuns()
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(2, 2);
        ClassicMatch match = Start(rom, config, 0x6C);
        byte[] state = match.SaveState();
        state[0x650 + 4] &= 0x7F;                                             // object 4 is a human's
        match.LoadState(state);
        var humans = new HumanControl();
        humans.SetObject(1, 0x00);
        humans.SetObject(2, 0x01);
        humans.SetObject(5, 0x04);
        match.Humans = humans;

        var pads = new byte[12];
        int start = -1, x = 0, furthest = 0;
        for (int s = 0; s < 3000 && (start < 0 || s - start < 900); s++)
        {
            if (start < 0 && match.Ram[0x59] == 2 && match.Ram[0x5C] == 0) { start = s; x = furthest = X(match.Ram, 4); }
            pads[0] = (byte)(s % 2 == 0 ? 0x80 : 0);                         // human 1 (object 0): A, for every kickoff
            pads[4] = 0x01;                                                   // human 5 (object 4): Right
            match.Step(pads);
            if (start >= 0) furthest = Math.Max(furthest, X(match.Ram, 4));
        }

        Assert.True(start >= 0, "the ball never came into play");
        output.WriteLine($"object 4 from X ${x:X3} at step {start}: furthest ${furthest:X3} in 900 steps");
        Assert.True(furthest - x > 0x100, $"furthest {furthest:X3}");
    }

    private static int X(ReadOnlySpan<byte> ram, int obj) => ram[0x314 + obj] | ram[0x327 + obj] << 8;

    [Fact]
    public void PollKeepsTheEdgeRulePerHuman()
    {
        var humans = new HumanControl();
        var pads = new byte[12];
        pads[6] = 0x81;
        HumanWindow.Poll(humans, pads);
        Assert.Equal(0x81, humans.Record(7)[0]);
        Assert.Equal(0x81, humans.Record(7)[1]);
        pads[6] = 0xC1;
        HumanWindow.Poll(humans, pads);
        Assert.Equal(0xC1, humans.Record(7)[0]);
        Assert.Equal(0x40, humans.Record(7)[1]);
        Assert.Throws<ArgumentException>(() => HumanWindow.Poll(humans, new byte[4]));
    }
}
