using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Shots;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Core.Tests.Shots;

/// <summary>E27.f: custom supers (docs/CONTENT_PACKS.md §3.6): phases of parts read by Core from the match's super table.</summary>
public sealed class CustomSuperTests
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static SuperPhase Phase(int speed, int lift, PhaseEnd end = PhaseEnd.Frames, int frames = 16, int next = -1, params int[] looks)
    {
        var p = new SuperPhase { Speed = speed, Lift = lift, End = end, Frames = frames, Next = next };
        foreach (int look in looks.Length == 0 ? new[] { 0x85 } : looks) p.Steps.Add(new SuperStep(3, look));
        return p;
    }

    private static CustomSuper Super(string key, params SuperPhase[] phases)
    {
        var s = new CustomSuper(key);
        s.Phases.AddRange(phases);
        return s;
    }

    [SkippableFact]
    public void PhasesOfPartsRetraceBrazilsSuper()
    {
        // $1D: subtype 9 (speed 4, lift 6, timer 0, next $A7 = $27 after the touch-down), $27: subtype 8 (speed 4, lift 0, timer $7F,
        // next $1D; its script ends the link after 4 frames with $FF). Same parts as phases: the same path and ball frames.
        ClassicPrgRom rom = Rom();
        ShotPath classic = ShotPreview.Run(rom, ShotRule.Original, 0x1D);
        SuperPhase hop = Phase(4, 6, PhaseEnd.Landing, next: 1), roll = Phase(4, 0, PhaseEnd.Frames, 0x7F, next: 0);
        hop.Steps.Clear(); hop.Steps.Add(new SuperStep(1, 0x20)); hop.Steps.Add(new SuperStep(1, 0x21));
        roll.Steps.Clear(); foreach (int look in new[] { 0x1E, 0x1F, 0x1E, 0x1F }) roll.Steps.Add(new SuperStep(1, look));
        roll.After = FramesEnd.Next;
        CustomSuper own = Super("test/brazil", hop, roll);
        ShotPath custom = ShotPreview.Run(rom, ShotRule.Original, own);
        Assert.Equal(classic.End, custom.End);
        Assert.Equal(classic.Frames.Count, custom.Frames.Count);
        for (int f = 0; f < classic.Frames.Count; f++)
        {
            ShotFrame a = classic.Frames[f], b = custom.Frames[f];
            Assert.True(a.X == b.X && a.Y == b.Y && a.Z == b.Z && a.Animation == b.Animation,
                $"frame {f}: classic ({a.X:X},{a.Y:X},{a.Z},{a.Animation:X2}) custom ({b.X:X},{b.Y:X},{b.Z},{b.Animation:X2})");
        }
        Assert.Equal(new byte[] { 0x31, 0x32, 0x31 }, custom.Chain.Take(3).ToArray());
        Assert.All(custom.Frames.Where(f => f.Super >= 0x31), f => Assert.Equal(4, f.Subtype));
    }

    [SkippableFact]
    public void EachPartDoesWhatItSays()
    {
        ClassicPrgRom rom = Rom();
        // Speed 0: the ball stands for the phase's frames, then flies on.
        ShotPath stand = ShotPreview.Run(rom, ShotRule.Original, Super("t/stand", Phase(0, 0, frames: 20, next: 1), Phase(8, 0, frames: 60)));
        Assert.Equal(stand.Frames[2].X, stand.Frames[15].X);
        Assert.True(stand.Frames[40].X > stand.Frames[15].X + 0x20);

        // While a phase's timer runs the ball keeps its vertical speed ($04C9 is the ball's gravity hold $04BD+12): flat at lift 0,
        // a straight climb at lift 2. Gravity acts in a phase that lasts until the landing: a lighter one hops longer.
        ShotPath flat = ShotPreview.Run(rom, ShotRule.Original, Super("t/flat", Phase(8, 0, frames: 30)));
        Assert.Equal(flat.Frames[3].Z, flat.Frames[25].Z);
        ShotPath climb = ShotPreview.Run(rom, ShotRule.Original, Super("t/climb", Phase(8, 2, frames: 30)));
        Assert.Equal(climb.Frames[20].Z - climb.Frames[10].Z, climb.Frames[25].Z - climb.Frames[15].Z);
        SuperPhase heavy = Phase(4, 4, PhaseEnd.Landing), light = Phase(4, 4, PhaseEnd.Landing);
        light.Gravity = 0x40;
        int Air(ShotPath p) => p.Frames.TakeWhile(f => f.Super == 0x31).Count();
        int heavyAir = Air(ShotPreview.Run(rom, ShotRule.Original, Super("t/heavy", heavy)));
        int lightAir = Air(ShotPreview.Run(rom, ShotRule.Original, Super("t/light", light)));
        Assert.True(lightAir > heavyAir + 5, $"hops: gravity 128 {heavyAir} frames, 64 {lightAir}");

        // Aim offset: up the field, then down, then the goal: a zigzag.
        var up = Phase(8, 2, frames: 20, next: 1); up.AimY = -0x100;
        var down = Phase(8, 2, frames: 20, next: 2); down.AimY = 0x100;
        ShotPath zig = ShotPreview.Run(rom, ShotRule.Original, Super("t/zig", up, down, Phase(8, 2, PhaseEnd.Distance)));
        Assert.True(zig.Frames[18].Y < zig.Frames[2].Y, "first phase goes up");
        Assert.True(zig.Frames[38].Y > zig.Frames[22].Y, "second phase goes down");
        ShotPath straight = ShotPreview.Run(rom, ShotRule.Original, Super("t/straight", Phase(8, 2, frames: 20)));
        Assert.True(straight.Frames.Count > 16, $"straight: {straight.End} after {straight.Frames.Count}");
        Assert.True(zig.Frames[16].Y - zig.Frames[2].Y < straight.Frames[16].Y - straight.Frames[2].Y - 0x20, "the offset bends the path");

        // The speed clamp: speed 32 without the clamp outruns speed 32 with it.
        var fast = Phase(32, 0, frames: 12); fast.Gravity = 0;
        var free = Phase(32, 0, frames: 12); free.Gravity = 0; free.SpeedLimit = false;
        ShotPath clamped = ShotPreview.Run(rom, ShotRule.Original, Super("t/clamp", fast));
        ShotPath unclamped = ShotPreview.Run(rom, ShotRule.Original, Super("t/free", free));
        Assert.True(unclamped.Frames[8].X - unclamped.Frames[2].X > clamped.Frames[8].X - clamped.Frames[2].X, $"clamp: {clamped.Frames[8].X - clamped.Frames[2].X}, free: {unclamped.Frames[8].X - unclamped.Frames[2].X}");

        // Strength and clamp give the original's subtypes.
        Assert.Equal(4, new SuperPhase { Strength = 2 }.Subtype);
        Assert.Equal(1, new SuperPhase { Strength = 1 }.Subtype);
        Assert.Equal(3, new SuperPhase { Strength = 1, SpeedLimit = false }.Subtype);
    }

    [SkippableFact]
    public void BallFramesFollowTheSteps()
    {
        ClassicPrgRom rom = Rom();
        var p = Phase(8, 2, frames: 40, looks: new[] { 0x85, 0x86 });
        ShotPath path = ShotPreview.Run(rom, ShotRule.Original, Super("t/looks", p));
        byte[] looks = path.Frames.Take(12).Select(f => f.Animation).ToArray();
        Assert.Equal(new byte[] { 0x85, 0x85, 0x85, 0x86, 0x86, 0x86, 0x85, 0x85, 0x85, 0x86, 0x86, 0x86 }, looks);

        p.After = FramesEnd.Hold;
        path = ShotPreview.Run(rom, ShotRule.Original, Super("t/hold", p));
        Assert.All(path.Frames.Skip(6).Take(20), f => Assert.Equal(0x86, f.Animation));

        // Frames that end the phase: the chain goes on after 2 steps of 3 ticks, not after the 40 frames.
        var first = Phase(8, 2, frames: 40, next: 1, looks: new[] { 0x85, 0x86 }); first.After = FramesEnd.Next;
        path = ShotPreview.Run(rom, ShotRule.Original, Super("t/next", first, Phase(8, 0, frames: 30)));
        int switched = path.Frames.ToList().FindIndex(f => f.Super == 0x32);
        Assert.InRange(switched, 5, 8);

        var sound = new SuperPhase { Sound = 0x29 };
        sound.Steps.Add(new SuperStep(2, 1));
        sound.Steps.Add(new SuperStep(2, 2, 0x3E));
        Assert.Equal(new byte[] { 0xF1, 0x29, 2, 1, 0xF1, 0x3E, 2, 2, 0xFC, 1 }, sound.Script());
    }

    [Fact]
    public void IdsAreAllocatedPerMatch()
    {
        var a = Super("p/a", Phase(8, 0), Phase(8, 0)); var b = Super("p/b", Phase(8, 0, next: 0));
        var left = new TeamRecord(); var right = new TeamRecord();
        left.SetCustomSuper(2, a, 0x20); left.SetCustomSuper(4, b, 0x10);
        right.SetCustomSuper(0, a, 0x30);                                       // shared: ids once
        SuperTable table = SuperTable.ForTeams(new[] { left, right })!;
        Assert.Equal(0x31, table.IdOf("p/a"));
        Assert.Equal(0x33, table.IdOf("p/b"));
        Assert.Equal(2, table.Supers.Count);
        Assert.True(table.Find(0x34 | 0x80, out CustomSuper? s, out int phase) is false);
        Assert.True(table.Find(0x32, out s, out phase) && s!.Key == "p/a" && phase == 1);
        Assert.Null(SuperTable.ForTeams(new[] { new TeamRecord(), new TeamRecord() }));

        var state = new ClassicStepState { Teams = new[] { left, right } };
        Assert.NotNull(state.CustomSupers);
        using (ClassicStepState.Enter(state))
        {
            Assert.Equal(0x33, left.MatchSuperId(4));
            Assert.Equal(0x31, right.MatchSuperId(0));
        }
        Assert.Equal(0x20, left.SuperPower(2));
        left.SetSuper(2, 0x1D, 5);
        Assert.Null(left.CustomSuper(2));
        Assert.NotEqual(right.Canonical(), new TeamRecord().Canonical());

        var many = Enumerable.Range(0, 14).Select(i => Super($"p/{i}", Phase(8, 0), Phase(8, 0), Phase(8, 0), Phase(8, 0), Phase(8, 0), Phase(8, 0)));
        Assert.Throws<InvalidOperationException>(() => new SuperTable(many));
        Assert.Throws<ArgumentException>(() => new SuperTable(new[] { Super("p/bad", Phase(8, 0, next: 3)) }));
    }
}

/// <summary>E27.h: every classic super written as phases of parts (the editor's "new from this super") flies as the original.</summary>
public sealed class ClassicAsCustomTests
{
    [SkippableTheory]
    [InlineData(ShotRule.Original)]
    [InlineData(ShotRule.Hack)]
    public void ClassicSupersConvertExactly(ShotRule rule)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var differ = new List<string>();
        for (int id = 1; id <= 0x30; id++)
        {
            if (!ShotPreview.IsSuper(rule, id)) continue;
            ShotPath classic = ShotPreview.Run(rom, rule, (byte)id);
            CustomSuper own = ShotPreview.FromClassic(rom, rule, id, $"t/{id:x2}");
            Assert.Null(own.Problem());
            ShotPath custom = ShotPreview.Run(rom, rule, own);
            int n = Math.Min(classic.Frames.Count, custom.Frames.Count);
            int f = Enumerable.Range(0, n).FirstOrDefault(i => classic.Frames[i].X != custom.Frames[i].X || classic.Frames[i].Y != custom.Frames[i].Y
                || classic.Frames[i].Z != custom.Frames[i].Z || classic.Frames[i].Animation != custom.Frames[i].Animation, -1);
            if (f >= 0 || classic.Frames.Count != custom.Frames.Count || classic.End != custom.End)
                differ.Add($"${id:X2}: frame {f}, {classic.Frames.Count}/{custom.Frames.Count} frames, {classic.End}/{custom.End}");
        }
        Assert.True(differ.Count == 0, string.Join("\n", differ));
    }
}
