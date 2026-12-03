using System.Collections.Concurrent;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>
/// E8.g probe: the versus screen and matches of the new modes through the presentation (as the client's PpuFrameSource), random pads and
/// settings, in parallel on the full ROM with every ROM read recorded (<see cref="ClassicPrgRom.ReadObserver"/>); then every byte read
/// is looked up in the pack's sparse ROM. Run with KUNIO_SPARSE_PROBE=&lt;pack dir&gt; [KUNIO_SPARSE_N matches, KUNIO_SPARSE_STEPS].
/// </summary>
public sealed class SparseRomProbe
{
    private readonly ITestOutputHelper _out;
    public SparseRomProbe(ITestOutputHelper output) => _out = output;

    [SkippableFact]
    public void ReadsOfRandomMatchesAreInThePack()
    {
        string? packPath = Environment.GetEnvironmentVariable("KUNIO_SPARSE_PROBE");
        Skip.If(packPath == null, "probe only");
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        ResolvedContent content = ContentPack.LoadSet(packPath!);
        ClassicPrgRom pack = content.Rom;
        ClassicSoundImage? sound = content.SoundImage is { } file ? new ClassicSoundImage(file.AsSpan(2), (ushort)(file[0] | file[1] << 8)) : null;
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        byte[] chr = LocalAssets.Rom!.Chr;
        int count = int.Parse(Environment.GetEnvironmentVariable("KUNIO_SPARSE_N") ?? "64");
        int limit = int.Parse(Environment.GetEnvironmentVariable("KUNIO_SPARSE_STEPS") ?? "20000");
        var prg = new byte[ClassicPrgRom.Size];
        var chrRead = new byte[ClassicPrgRom.ChrSize];
        int whole = 0;
        var log = new ConcurrentBag<string>();
        ClassicPrgRom.ReadObserver = (kind, offset) =>
        {
            if (kind == ClassicPrgRom.ReadPrg) prg[offset] = 1;
            else if (kind == ClassicPrgRom.ReadChrByte) chrRead[offset] = 1;
            else whole = 1;
        };
        try
        {
            for (int team = 0; team < MatchConfig.TeamCount; team++)
                for (int c = 0; c < TeamLineup.Positions; c++) PlayerCards.Read(rom, team, c);
            Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, n =>
            {
                var random = new Random(n);
                int t0 = random.Next(14), t1 = (t0 + 1 + random.Next(13)) % 14;
                int humans1 = random.Next(2);
                var config = new MatchConfig(1, humans1, (MatchMode)random.Next(3), random.Next(2) == 0, MatchConfig.MinOvertimeSeconds,
                    random.Next(2) == 0, 0, false, MatchConfig.MinHalfSeconds, BotSpeed.Normal, 20 * random.Next(6), random.Next(5), random.Next(5),
                    (FieldSurface)random.Next(3), random.Next(4), random.Next(4), t0, t1,
                    lineup0: Lineup(random, 0, 1), lineup1: humans1 > 0 ? Lineup(random, 1, 1) : null);
                int extra = int.Parse(Environment.GetEnvironmentVariable("KUNIO_SPARSE_AFTER_VERSUS") ?? "0");
                int afterOver = -1;
                Run(rom, chr, MatchStarter.Versus(config, rom, (ushort)random.Next(65536)), null, random, 3000 + extra,
                    ram => MatchStarter.VersusOver(ram) && (extra == 0 || ++afterOver >= extra));
                byte[] start = MatchStarter.Start(config, rom, (ushort)random.Next(65536)).Ram.ToArray();
                if (random.Next(2) == 0) start[0x55A] = T358Music.List[random.Next(T358Music.List.Length)];   // E14.h.5: the chosen tune
                bool over = Run(rom, chr, start, new MatchRules(config, true), random, limit, ram => MatchRules.IsOver(ram),
                    sound, config);
                log.Add($"{n}: {t0} vs {t1} mode {config.Mode} over {over}");
            });
        }
        finally { ClassicPrgRom.ReadObserver = null; }

        _out.WriteLine($"{log.Count} runs; PRG bytes read {prg.Count(b => b != 0)}, CHR {chrRead.Count(b => b != 0)}, whole-span reads {whole}");
        var missing = new List<string>();
        for (int o = 0; o < prg.Length; o++)
        {
            if (prg[o] == 0 || pack.HasPrg(o)) continue;
            int end = o;
            while (end + 1 < prg.Length && prg[end + 1] != 0 && !pack.HasPrg(end + 1)) end++;
            missing.Add($"PRG 0x{o:X5}-0x{end:X5} ({o / 0x4000:X2}:{0x8000 + o % 0x4000:X4}, {end - o + 1} bytes)");
            o = end;
        }

        for (int i = 0; i < chrRead.Length; i++)
            if (chrRead[i] != 0 && !pack.HasChrByte(i)) { missing.Add($"CHR 0x{i:X5}"); break; }
        foreach (string m in missing) _out.WriteLine(m);
        Assert.True(missing.Count == 0, $"{missing.Count} ranges read but not in the pack");
    }

    // A human team's line-up as the locker room may leave it: any formation, the characters in any order.
    private static TeamLineup Lineup(Random random, int team, int humans)
    {
        TeamLineup d = TeamLineup.Default(team, humans);
        byte[] characters = d.Characters.ToArray();
        for (int i = characters.Length - 1; i > 0; i--) { int k = random.Next(i + 1); (characters[i], characters[k]) = (characters[k], characters[i]); }
        return new TeamLineup((Formation)random.Next(3), characters, d.Controllers, d.Captain);
    }

    private static bool Run(ClassicPrgRom rom, byte[] chr, byte[] state, MatchRules? rules, Random random, int limit, Func<byte[], bool> done,
        ClassicSoundImage? sound = null, MatchConfig? config = null)
    {
        var ram = (byte[])state.Clone();
        var p = new ClassicPresentation(chr) { Field = new FieldLayer(), Sprites = new SpriteLayer(), ConsoleFieldLines = false };
        p.StepState.ViewRule = ClassicViewRule.Wide;
        p.StepState.Rules = rules;
        p.StepState.Sound = sound;
        p.InterruptsFromState(ram);
        var canvas = new byte[ModernView.Width(ClassicViewRule.Wide) * ModernView.Height(ClassicViewRule.Wide)];
        var pads = new byte[4];
        for (int steps = 0; steps < limit && !done(ram); steps++)
        {
            if (steps % 8 == 0) { pads[0] = (byte)random.Next(256); pads[1] = (byte)random.Next(256); }
            if (rules != null && MatchRules.Held(p.StepState))
            {
                // The locker room (LockerRoomView.EndBreak): a tune, the tactics bytes and the line-ups of the human teams.
                if (random.Next(2) == 0) ram[0x55A] = T358Music.List[random.Next(T358Music.List.Length)];
                for (int side = 0; side < 2; side++)
                    ram[0x5D3 + side] = (byte)(random.Next(3) | random.Next(3) << 2 | random.Next(3) << 4 | random.Next(3) << 6);
                if (config != null)
                    for (int team = 0; team < 2; team++)
                        if (config.Humans(team) > 0)
                            MatchRules.WriteLineup(ram, team == config.HostTeam ? 0 : 1, Lineup(random, team, config.Humans(team)), Teams.FirstCharacter(config.Team(team)));
                rules.EndBreak(ram, rom, p.StepState);
            }
            p.Step(ram, rom, pads, frame => ModernView.Compose(p, frame, canvas));
        }

        return done(ram);
    }
}
