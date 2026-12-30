using System;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E6.b: the twelve humans' state outside the RAM (research/notes/TWELVE_PLAYERS.md §3.1).</summary>
public sealed class HumanControlTests
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    // A 2-a-side match with rules from seed $6B, then 4000 steps of random pads (changed every 5 steps, no Start/Select).
    private static ClassicMatch Played(ClassicPrgRom rom, Action<ClassicMatch>? before = null)
    {
        var config = new MatchConfig(2, 2, goalReplays: false);
        var match = new ClassicMatch(rom, MatchStarter.Start(config, rom, 0x6B).Ram) { Rules = new MatchRules(config) };
        before?.Invoke(match);
        var random = new Random(0xE6B);
        var pads = new byte[match.Humans == null ? 4 : 12];                  // E6.c: a match with humans steps with 12 bytes
        for (int s = 0; s < 4000; s++)
        {
            if (s % 5 == 0) for (int p = 0; p < 4; p++) pads[p] = (byte)(random.Next(256) & 0xCF);
            match.Step(pads);
        }

        return match;
    }

    private static HumanControl Sample()
    {
        var humans = new HumanControl();
        humans.SetObject(1, 0x00);
        humans.SetObject(2, 0x01);
        humans.SetObject(3, 0x04);
        humans.SetObject(12, 0x0B);
        humans.SetCaptain(0, 3);
        humans.SetCaptain(1, 2);
        for (int h = 1; h <= HumanControl.Humans; h++)
        {
            Span<byte> record = humans.Record(h);
            for (int i = 0; i < HumanControl.RecordSize - 1; i++) record[i] = (byte)(h * 17 + i * 31);
            record[HumanControl.RecordSize - 1] = (byte)(h & 0x0F);
        }

        return humans;
    }

    [Fact]
    public void RoundTrips()
    {
        HumanControl a = Sample();
        var bytes = new byte[HumanControl.Size];
        a.Save(bytes);
        Assert.Equal(134, HumanControl.Size);
        Assert.Equal(3, a.Captain(0));
        Assert.Equal(2, a.Captain(1));
        var b = new HumanControl();
        b.Load(bytes);
        var again = new byte[HumanControl.Size];
        b.Save(again);
        Assert.Equal(bytes, again);
        Assert.Equal(0x04, b.Object(3));
        Assert.Equal(HumanControl.None, b.Object(5));
        Assert.Equal(12, b.HumanOf(0x0B));
        Assert.Equal(0, b.HumanOf(0x02));
        Assert.True(b.Active);
        b.Clear();
        Assert.False(b.Active);
    }

    [Fact]
    public void RejectsBytesItCannotProduce()
    {
        var good = new byte[HumanControl.Size];
        Sample().Save(good);
        int Obj(int human) => (human - 1) * (1 + HumanControl.RecordSize);
        foreach (var (at, value) in new[]
                 {
                     (Obj(5), (byte)0x0C),                         // the ball
                     (Obj(5), (byte)0x80),
                     (Obj(5), (byte)0x00),                         // human 1 drives object 0
                     (Obj(1) + HumanControl.RecordSize, (byte)0x10), // press counter
                     (HumanControl.Size - 1, (byte)13),            // captain
                 })
        {
            var bad = (byte[])good.Clone();
            bad[at] = value;
            var target = Sample();
            Assert.Throws<ArgumentException>(() => target.Load(bad));
            var after = new byte[HumanControl.Size];
            target.Save(after);
            Assert.Equal(good, after);                                // nothing changed
        }

        var humans = new HumanControl();
        humans.SetObject(1, 0x02);
        Assert.Throws<InvalidOperationException>(() => humans.SetObject(3, 0x02));
        humans.SetObject(2, 0x05);                                  // E6.d: a human plays on its object's side (host side swaps)
        Assert.Throws<ArgumentOutOfRangeException>(() => humans.SetCaptain(2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => humans.SetCaptain(0, 13));
        Assert.Throws<ArgumentOutOfRangeException>(() => humans.SetObject(1, 0x0C));
        Assert.Throws<ArgumentOutOfRangeException>(() => humans.SetObject(13, 0x01));
        Assert.Throws<ArgumentOutOfRangeException>(() => humans.Record(0));
        humans.SetObject(1, HumanControl.None);
        humans.SetObject(3, 0x02);
    }

    // E47.e.1: simulation 24 tracks field uploads. The six changed final bytes match
    // the renderer. Simulation 23 gave 0x4D09F34737C24249 on this same input.
    private const ulong ClassicPlayedHash = 0x1B82D22CABC2EBD1UL;

    /// <summary>Without humans the classic snapshot retains its fixed layout.
    /// The zero-filled extension leaves the hash of its prefix unchanged.</summary>
    [SkippableFact]
    public void ClassicSnapshotAndHashUnchanged()
    {
        ClassicMatch match = Played(Rom());
        Assert.Null(match.Humans);
        Assert.Equal(2078, ClassicMatch.SnapshotSize);                           // E44.a: +6 bytes of replay state
        Assert.Equal(ClassicMatch.SnapshotSize, match.SaveState().Length);
        Assert.Equal(ClassicPlayedHash, match.Hash());
        byte[] saved = match.SaveState();                                         // E23.b/E32.c appended the super shot and skill states (zero here)
        int tail = T358Supers.Size + GoalReplay.Size + T358Skills.Size;
        Assert.Equal(ClassicPlayedHash, ClassicMatch.Hash(saved.AsSpan(0, ClassicMatch.SnapshotSize - tail)));
        Assert.Equal(new byte[tail], saved.AsSpan(ClassicMatch.SnapshotSize - tail).ToArray());
    }

    [SkippableFact]
    public void ExtendedSnapshotCarriesTheHumans()
    {
        ClassicPrgRom rom = Rom();
        ClassicMatch match = Played(rom, m => m.Humans = new HumanControl());
        Assert.Equal(ClassicMatch.SnapshotSize + HumanControl.Size, ClassicMatch.ExtendedSnapshotSize);
        Assert.NotEqual(ClassicPlayedHash, match.Hash());          // the humans' bytes are hashed while set
        Assert.Equal(ClassicMatch.Hash(match.SaveState()), match.Hash());

        match.Humans = Sample();
        byte[] saved = match.SaveState();
        Assert.Equal(ClassicMatch.ExtendedSnapshotSize, saved.Length);
        ulong hash = match.Hash();

        var copy = new ClassicMatch(rom, saved) { Rules = match.Rules };
        Assert.NotNull(copy.Humans);
        Assert.Equal(saved, copy.SaveState());
        Assert.Equal(hash, copy.Hash());

        copy.Humans!.Record(7)[3] ^= 1;                                 // one gesture byte of one human
        Assert.NotEqual(hash, copy.Hash());
        copy.Humans.Record(7)[3] ^= 1;
        copy.Humans.SetObject(5, 0x06);
        Assert.NotEqual(hash, copy.Hash());

        // A classic snapshot clears the humans; a bad extended one changes nothing.
        copy.LoadState(saved.AsSpan(0, ClassicMatch.SnapshotSize));
        Assert.Null(copy.Humans);
        byte[] bad = (byte[])saved.Clone();
        bad[ClassicMatch.SnapshotSize] = 0x0C;
        Assert.Throws<ArgumentException>(() => copy.LoadState(bad));
        Assert.Null(copy.Humans);
        Assert.Equal(saved.AsSpan(0, ClassicMatch.SnapshotSize).ToArray(), copy.SaveState());
    }
}
