using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E30.b (docs/UPDATES.md §1): the golden match of <see cref="SimulationVersion"/>. A fixed start and a fixed pad stream through
/// <see cref="ClassicMatch"/> give a fixed state hash. If this fails, a change altered a match's result: bump
/// <see cref="SimulationVersion.Current"/> and put the new hash for it here (a build of another simulation version cannot watch
/// or play with this one).
/// </summary>
public class SimulationVersionTests(ITestOutputHelper output)
{
    private static readonly Dictionary<ushort, ulong> Golden = new()
    {
        [1] = 0xA5F09BEA7FFD1D24UL,
        [2] = 0xA5F09BEA7FFD1D24UL, // E32.c-g: Hack skill rules and input assist; the golden match runs without MatchRules
        [3] = 0xA5F09BEA7FFD1D24UL, // E32.i: Hack A/B on the ball (after v0.3.1); the golden match runs without MatchRules
        [4] = 0xA5F09BEA7FFD1D24UL, // E32.j: ball stand actions in Hack only
        [5] = 0xA5F09BEA7FFD1D24UL, // E35.b: contact ends authored skills in the same step. No skills in this match.
        [6] = 0xA5F09BEA7FFD1D24UL, // E35.c: the skill cursor carries the resolved hit. No skills in this match.
        [7] = 0xA5F09BEA7FFD1D24UL, // E32.l: Hack only, keep possession through a running reception kick.
        [8] = 0xA5F09BEA7FFD1D24UL, // E32.m: Hack human knee input. This match uses classic controls.
        [9] = 0xA5F09BEA7FFD1D24UL, // E32.n: online carrier controls. The golden match is offline.
        [10] = 0xA5F09BEA7FFD1D24UL, // E38.a: the golden match keeps the 20 Hz default.
        [11] = 0xA5F09BEA7FFD1D24UL, // E41.i: AI reads ordinary page-one data at 03:9ABC.
        [12] = 0xA5F09BEA7FFD1D24UL, // E25.ag: in-match penalties are online only.
        [13] = 0xA5F09BEA7FFD1D24UL, // E42.c.1: extended field music fallback is online only.
        [14] = 0xA5F09BEA7FFD1D24UL, // E42.o: centre passes in the port. The ROM reference match uses no rules.
        [15] = 0xA5F09BEA7FFD1D24UL, // E42.w: Hack slide knee input. This match uses classic controls.
        [16] = 0xA5F09BEA7FFD1D24UL, // E42.ab: Hack shot phase timing only. The golden match uses Original.
        [17] = 0xA5F09BEA7FFD1D24UL, // E42.ac: restart calls in playable matches only.
        [18] = 0xA5F09BEA7FFD1D24UL, // E44.a: goal replays only in playable matches.
        [19] = 0xA5F09BEA7FFD1D24UL, // E46.k: Prime routes unused pads in configured matches.
        [20] = 0xA5F09BEA7FFD1D24UL, // E44.c: configurable replay timing only in playable matches.
        [21] = 0xA5F09BEA7FFD1D24UL, // E44.d: Last shot lead time in playable matches.
        [22] = 0xA5F09BEA7FFD1D24UL, // E46.n: Prime penalty pads in configured matches.
        [23] = 0xA5F09BEA7FFD1D24UL, // E28.g: R5 only in configured matches.
        [24] = 0xA76968B42E5A7853UL, // E47.d: headless field uploads control footprint reuse and carrier decisions.
        [25] = 0xA76968B42E5A7853UL, // E47.o: restart takers in configured games and playable career only.
        [26] = 0xA76968B42E5A7853UL, // E47.l.1: R5 keeper orders only.
        [27] = 0xA76968B42E5A7853UL, // E47.l.2: R5 field decisions only.
        [28] = 0xA76968B42E5A7853UL, // E47.l.2.1: R5 order handlers only.
        [29] = 0xA76968B42E5A7853UL, // E47.l.2.2: R5 keeper pass targets.
        [30] = 0xA76968B42E5A7853UL, // E47.l.2.2.1: R5 restart targets and keeper jump.
        [31] = 0xA76968B42E5A7853UL, // E47.l.2.2.1.1: R5 kick requests and busy receivers.
        [32] = 0xA76968B42E5A7853UL, // E9.d: all Minibattle levels use pad inputs. Raw CPU trace unchanged.
    };

    [SkippableFact]
    public void TheGoldenMatchHashBelongsToTheCurrentSimulationVersion()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var options = new ClassicMatchOptions(0, 11, 0x20, 1, 0x2525, new ClassicMatchEnvironment(0, 0, 0x50, 0, 0, 0, 0, 0));
        var match = ClassicMatch.NewMatch(prg, options);
        var random = new Random(0x5130);
        for (int i = 0; i < 6000; i++)
            match.Step(new[] { (byte)random.Next(256), (byte)random.Next(256), (byte)0, (byte)0 });
        ulong hash = match.Hash();
        output.WriteLine($"simulation version {SimulationVersion.Current}: golden hash 0x{hash:X16} after 6000 steps");
        Assert.True(Golden.ContainsKey(SimulationVersion.Current), "Add the golden hash of the new simulation version.");
        Assert.Equal(Golden[SimulationVersion.Current], hash);
    }
}
