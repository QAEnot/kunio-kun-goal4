using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Nes.Oracle;
using Kunio.Nes.Oracle.T358;

namespace Kunio.Game.Content.Tests;

/// <summary>E14.h.5: the T358 hack's music through the original's sound driver (needs the private T358 ROM and the original ROM).</summary>
public sealed class T358MusicTests
{
    private static string T358Path => Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");

    private static byte[] T358()
    {
        Skip.IfNot(File.Exists(T358Path), "Private T358 ROM not available.");
        return File.ReadAllBytes(T358Path);
    }

    private static ClassicSoundImage Image(byte[] file) => new(file.AsSpan(2), (ushort)(file[0] | file[1] << 8));

    [SkippableFact]
    public void TheImageHoldsTheHacksTable()
    {
        byte[] file = T358Music.PackFile(T358());
        Assert.Equal(T358Music.FileSize, file.Length);
        ClassicSoundImage image = Image(file);
        Assert.Equal(0xBDAF, image.Table);
        int Song(int sound) => image[image.Table + 2 * (sound - 1)] | image[image.Table + 2 * (sound - 1) + 1] << 8;
        Assert.Equal(new[] { 0xAB51, 0xAEFD, 0xB1D9, 0xB5AB, 0xB9A1, 0x7C4F }, Enumerable.Range(0x51, 6).Select(Song));
        Assert.Equal(0x9442, Song(1));                                          // the original's tunes stay where they were
        Assert.Throws<ArgumentException>(() => T358Music.PackFile(new byte[100]));
        Assert.Throws<PackValidationException>(() => T358Music.Parse(new byte[10], "t", "audio/x.bin"));
    }

    /// <summary>
    /// The hack's music screen plays tune $51 when the cursor moves down (frame 2699 of the run below, then $52 at 2759): the APU writes of
    /// its driver in those frames are the writes of the original's driver (<see cref="ClassicSoundDriver"/>) reading the sound image.
    /// </summary>
    [SkippableFact]
    public void TheOriginalsDriverPlaysTheHacksTuneAsTheHackDoes()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        byte[] t358 = T358();
        var m = new T358Machine(t358) { ApuLog = new List<string>() };
        // The E14.h survey's schedule to the locker room, Left to Музыка, Start, then Down: the cursor's tune.
        var presses = new List<(int Frame, byte Mask, int Port)> { (350, 0x08, 0), (450, 0x08, 0) };
        for (int f = 560; f <= 2200; f += 60) { presses.Add((f, 0x01, 0)); presses.Add((f, 0x01, 1)); }
        presses.AddRange(new (int, byte, int)[] { (2500, 0x40, 0), (2560, 0x08, 0), (2700, 0x20, 0) });
        for (int i = 1; i < 2759; i++)
        {
            for (int p = 0; p < 2; p++) m.Pads[p] = (byte)presses.Where(x => x.Port == p && i >= x.Frame && i < x.Frame + 6).Select(x => (int)x.Mask).DefaultIfEmpty(0).Max();
            m.RunFrame();
        }
        // Frame → the writes to the four channels ($4000-$400F) of the hack's driver.
        var hack = new SortedDictionary<int, List<string>>();
        foreach (string line in m.ApuLog!)
        {
            string[] part = line.Split(' ');
            int frame = int.Parse(part[0]);
            int address = Convert.ToInt32(part[3], 16);
            if (frame < 2699 || address > 0x400F) continue;
            if (!hack.TryGetValue(frame, out List<string>? list)) hack[frame] = list = new List<string>();
            list.Add($"{address:X4}={part[4]}");
        }
        Assert.True(hack.Count > 40, $"only {hack.Count} frames with writes");

        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        ClassicSoundImage image = Image(T358Music.PackFile(t358));
        var ram = new byte[ClassicMatch.StateSize];
        var apu = new ClassicApu();
        var ours = new List<List<string>>();
        List<string> current = new();
        apu.Write = (a, v) => { if (a <= 0x400F) current.Add($"{a:X4}={v:X2}"); };
        ClassicSoundDriver.Request(ram, rom, 0, apu, image);
        ClassicSoundDriver.Request(ram, rom, 0x51, apu, image);
        for (int f = 0; f < 70; f++)
        {
            current = new List<string>();
            ClassicSoundDriver.Update(ram, rom, apu, image);
            ours.Add(current);
        }

        // The hack's frames against ours with the best alignment; the first frames differ by what played before (the locker room's tune
        // there, silence here: volumes and repeated period writes), so frames from the fifth on are compared.
        List<List<string>> theirs = hack.Values.ToList();
        int best = 0, compared = 0;
        for (int shift = -3; shift < 4; shift++)
        {
            int equal = 0, n = 0;
            for (int i = 5; i < theirs.Count; i++)
            {
                if (i + shift < 0 || i + shift >= ours.Count) continue;
                n++;
                if (ours[i + shift].SequenceEqual(theirs[i])) equal++;
            }
            if (equal > best) (best, compared) = (equal, n);
        }
        Assert.True(compared >= 40 && best == compared, $"equal frames {best} of {compared}");
    }

    /// <summary>A match whose tune (<c>$055A</c>, 02/0B's byte) is a T358 one plays it at the kickoff when the match has the sound image; the
    /// first half runs on with it.</summary>
    [SkippableFact]
    public void AMatchPlaysTheChosenT358Tune()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        ClassicSoundImage image = Image(T358Music.PackFile(T358()));
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new Kunio.Game.Core.Flow.MatchConfig();
        byte[] start = Kunio.Game.Core.Flow.MatchStarter.Start(config, rom, 0x1357).Ram.ToArray();
        start[0x55A] = 0x53;
        var match = new ClassicMatch(rom, start) { Rules = new Kunio.Game.Core.Flow.MatchRules(config), Sound = image };
        int writes = 0;
        match.Apu.Write = (_, _) => writes++;
        bool played = false;
        for (int s = 0; s < 1500; s++)
        {
            match.Step(new byte[] { (byte)(s % 40 == 0 ? 0x80 : 0), 0, 0, 0 });
            played |= match.Ram[0x700] == 0x53;
        }
        Assert.True(played, "tune $53 never started");
        Assert.True(writes > 1000, $"{writes} APU writes");
    }
}
