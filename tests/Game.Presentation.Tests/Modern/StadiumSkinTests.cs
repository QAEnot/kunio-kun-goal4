using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests;

public sealed class StadiumSkinTests
{
    [Fact]
    public void SharedClockMovesOnlyVisibleLayersAndRestartsClips()
    {
        var skin = new StadiumSkin(new byte[StadiumSkin.PitchSize], new byte[StadiumSkin.StandSize], new byte[6], 0);
        var owners = new byte[StadiumSkin.StandSize];
        owners[12] = 5;
        skin.AddMovingPicture(true, 10, 0, 1, 1, owners, 1, [1], _ => [0x12]);
        skin.SetLayerClock(1, (t, _, _) => t < 5 ? ((int)t, (int)t, 0) : null);
        skin.AddAnimation(true, 20, 0, 1, 1, owners, 2, 1, 1, [1, 1], StadiumSkin.Playback.Once,
            StadiumSkin.Activation.Goal, i => new byte[] { (byte)(0x21 + i) });
        skin.SetLayerClock(2, (t, _, _) => t < 2 ? null : ((int)(t - 2), -8, 1));
        byte At(int x, int y = 0) => skin.StandPixel(x, y, 0x0F, 0x30);
        skin.ShowCloth(0);
        Assert.Equal(0x11, At(10));
        skin.ShowCloth(1);
        Assert.Equal(0x0F, At(10));
        Assert.Equal(0x11, At(11));
        skin.ShowCloth(2);
        Assert.Equal(0x0F, At(12));
        Assert.Equal(0x20, At(12, 1));
        skin.ShowCloth(3);
        Assert.Equal(0x21, At(12, 1));
        skin.ShowCloth(5);
        Assert.Equal(0x0F, At(13));
        skin.ShowCloth(2);
        Assert.Equal(0x20, At(12, 1));
    }

    [Fact]
    public void MovingCrowdFollowsEventClockAndClampsAtMapEdge()
    {
        var skin = new StadiumSkin(new byte[StadiumSkin.PitchSize], new byte[StadiumSkin.StandSize], new byte[6], 0);
        skin.AddCrowd(true, 2, 1, 12, 14, new byte[StadiumSkin.StandSize], 1, 1, true,
            [[2],[2],[2],[2],[2]], (r, _) => Enumerable.Repeat((byte)(0x11 + r), 336).ToArray(), moving: true);
        skin.SetLayerClock(1, (t, trigger, elapsed) =>
            trigger == StadiumSkin.Activation.AwayGoal && elapsed >= 4 ? (elapsed - 4, 800, -5) : null);
        Assert.True(skin.HasCrowd);
        byte At() => skin.StandPixel(511, 0, 0x0F, 0x30);
        skin.ShowDecorations(400, 4, 0, StadiumSkin.Reaction.Goal);
        Assert.Equal(0x0F, At());
        skin.ShowDecorations(401, 3, 1, StadiumSkin.Reaction.Goal);
        Assert.Equal(0x0F, At());
        skin.ShowDecorations(402, 4, 1, StadiumSkin.Reaction.Goal);
        Assert.Equal(0x11, At());
        skin.ShowCloth(405);
        Assert.Equal(0x0F, At());
    }

    [Fact]
    public void VariableFrameLengthsLoopReverseAndHold()
    {
        int[] Frames(StadiumSkin.Playback mode) => Enumerable.Range(0, 10)
            .Select(t => StadiumSkin.FrameIndex(t, [2, 1, 3], mode)).ToArray();
        Assert.Equal(new[] { 0,0,1,2,2,2,0,0,1,2 }, Frames(StadiumSkin.Playback.Loop));
        Assert.Equal(new[] { 0,0,1,2,2,2,1,0,0,1 }, Frames(StadiumSkin.Playback.PingPong));
        Assert.Equal(new[] { 0,0,1,2,2,2,2,2,2,2 }, Frames(StadiumSkin.Playback.Once));
        Assert.Equal(0, StadiumSkin.FrameIndex(long.MaxValue, [1], StadiumSkin.Playback.PingPong));
        Assert.Throws<ArgumentOutOfRangeException>(() => StadiumSkin.FrameIndex(0, [0], StadiumSkin.Playback.Once));
    }

    [Fact]
    public void AnimatedLayersRevealLowerPixelsAndProtectLaterArtwork()
    {
        var skin = new StadiumSkin(new byte[StadiumSkin.PitchSize], new byte[StadiumSkin.StandSize], new byte[6], 0);
        var owners = new byte[StadiumSkin.StandSize];
        owners[32 * 512 + 287] = 5;
        byte[] data = [0x12, 0x23];
        skin.AddAnimation(true, 284, 32, 6, 2, owners, 1, 2, 1, [1], StadiumSkin.Playback.Loop,
            StadiumSkin.Activation.Always, _ => data);
        skin.AddAnimation(true, 284, 32, 6, 2, owners, 2, 2, 1, [2, 3], StadiumSkin.Playback.Loop,
            StadiumSkin.Activation.Always, i => i == 0 ? new byte[] { 0x31, 0 } : new byte[] { 0, 0x31 });
        data[0] = 0;
        byte At(int x, int y = 32) => skin.StandPixel(x, y, 0x0F, 0x30);
        Assert.True(skin.ShowCloth(0));
        Assert.Equal(0x30, At(284));
        Assert.Equal(0x22, At(287, 33));
        Assert.False(skin.ShowCloth(1));
        Assert.True(skin.ShowCloth(2));
        Assert.Equal(0x11, At(284));
        Assert.Equal(0x30, At(287, 33));
        Assert.Equal(0x0F, At(287));
        Assert.Equal(0x0F, At(288));
    }

    [Fact]
    public void CustomPitchClipsObserveEventsEvenWithoutFans()
    {
        var skin = new StadiumSkin(new byte[StadiumSkin.PitchSize], new byte[StadiumSkin.StandSize], new byte[6], 0);
        for (int i = 1; i <= 5; i++)
            skin.AddAnimation(false, i, 0, 1, 1, new byte[StadiumSkin.PitchSize], (byte)i, 1, 1, [1, 1],
                StadiumSkin.Playback.Once, (StadiumSkin.Activation)i, j => new byte[] { (byte)(0x12 + j) });
        byte At(int x) => skin.FieldPixel(x, 0, 0, 0, 0x30, 0, 0);
        Assert.True(skin.HasReactions);
        skin.ShowCloth(20);
        Assert.Equal(0, At(1));
        skin.ShowDecorations(20, 0, 1);
        Assert.Equal(0x11, At(1));
        Assert.Equal(0, At(2));
        Assert.Equal(0x11, At(3));
        skin.ShowDecorations(21, 1, 0);
        Assert.Equal(0x12, At(2));
        Assert.Equal(0, At(3));
        skin.ShowDecorations(200, 120, 0, StadiumSkin.Reaction.Miss, 1);
        Assert.Equal(0, At(2));
        Assert.Equal(0x12, At(4));
        skin.ShowDecorations(201, -1, 0, StadiumSkin.Reaction.Victory, 0);
        Assert.Equal(0, At(4));
        Assert.Equal(0x11, At(5));
    }

    [Fact]
    public void DrumHitsFollowMalletContactsIncludingFastSkippedPhases()
    {
        var skin = new StadiumSkin(new byte[StadiumSkin.PitchSize], new byte[StadiumSkin.StandSize], new byte[6], 0);
        skin.AddEffect(true, 0, 0, 32, 32, new byte[StadiumSkin.StandSize], 1,
            StadiumSkin.Decoration.Drum, 0x22, 0x27, 0, 7, 5, false);
        int Hits(int side)
        {
            skin.ShowDecorations(0, 0, side);
            int hits = 0;
            for (int i = 1; i <= 96; i++)
            {
                skin.ShowDecorations(i, i, side);
                if (skin.DrumStrike) hits++;
                skin.ShowDecorations(i, i, side);
                Assert.False(skin.DrumStrike);
            }
            return hits;
        }
        Assert.Equal(10, Hits(1));
        Assert.Equal(20, Hits(0));
    }

    [Fact]
    public void ConfettiNeedsTheRightGoalEvenWithoutCrowdAndRestartsOnlyOnceOnCutaway()
    {
        var skin = new StadiumSkin(new byte[StadiumSkin.PitchSize], new byte[StadiumSkin.StandSize], new byte[6], 0);
        skin.AddEffect(true, 0, 0, 144, 144, new byte[StadiumSkin.StandSize], 1,
            StadiumSkin.Decoration.Confetti, 0x22, 0x27, 1, 5, 10, false);
        Assert.False(skin.HasCrowd);
        Assert.True(skin.HasReactions);
        var ram = new byte[2048];
        ram[0x59] = 2;
        void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++) { skin.TickCrowd(ram); skin.TickBoards(); }
        }
        byte[] Frame() => Enumerable.Range(0, 144 * 144).Select(i => skin.StandPixel(i % 144, i / 144, 0, 0x30)).ToArray();
        Step(4);
        var idle = Frame();
        skin.ObserveCrowd(ram, [new MatchFact(MatchAction.Shot, 3), new MatchFact(MatchAction.Frame, 3)]);
        Step(30);
        Assert.Equal(idle, Frame());
        skin.ObserveCrowd(ram, [new MatchFact(MatchAction.Goal, 2, 0)]);
        Step(30);
        Assert.Equal(idle, Frame());
        skin.ObserveCrowd(ram, [new MatchFact(MatchAction.Goal, 2, 1)]);
        Step(30);
        var burst = Frame();
        Assert.Contains((byte)0x21, burst);
        Step(91);
        Assert.Equal(idle, Frame());
        ram[0x59] = 5;
        ram[0x52B] = 1;
        Step(30);
        Assert.Equal(burst, Frame());
        Step(130);
        Assert.Equal(idle, Frame());
        ram[0x59] = 8;
        Step(1);
        Assert.Equal(idle, Frame());
    }

    [Fact]
    public void DrumTempoAndSmokeRespectTriggerBoundsLayerAndScoreboard()
    {
        var skin = new StadiumSkin(new byte[StadiumSkin.PitchSize], new byte[StadiumSkin.StandSize], new byte[6], 0);
        var owners = new byte[StadiumSkin.StandSize];
        owners[16 * 512 + 16] = 3;
        skin.AddEffect(true, 0, 0, 32, 32, owners, 1, StadiumSkin.Decoration.Drum, 0x22, 0x27, 0, 5, 5, false);
        skin.AddEffect(true, 272, 32, 32, 32, owners, 2, StadiumSkin.Decoration.Smoke, 0x22, 0x27, 1, 5, 8, true);
        byte At(int x, int y) => skin.StandPixel(x, y, 0, 0x30);
        byte[] Drum() => Enumerable.Range(0, 1024).Select(i => At(i % 32, i / 32)).ToArray();
        skin.ShowDecorations(3, -1, -1);
        var normal = Drum();
        Assert.Equal(0, At(16, 16));
        Assert.Equal(0, At(287, 63));
        skin.ShowDecorations(3, 32, 1);
        Assert.Equal(normal, Drum());
        Assert.Equal(0x21, At(287, 63));
        Assert.Equal(0, At(288, 63));
        Assert.Equal(0, At(287, 64));
        skin.ShowDecorations(3, 32, 0);
        Assert.Equal(0, At(287, 63));
        Assert.False(normal.SequenceEqual(Drum()));
        var fast = Drum();
        skin.ShowDecorations(6, -1, -1);
        Assert.Equal(fast, Drum());
        Assert.False(skin.ShowDecorations(6, -1, -1));
    }

    private static StadiumSkin FanSections(bool wave)
    {
        var layer = new byte[StadiumSkin.StandSize];
        layer[3] = 0x2A;
        var skin = new StadiumSkin(new byte[StadiumSkin.PitchSize], layer, new byte[6], 0);
        Array.Fill(layer, (byte)1);
        layer[3] = 2;
        for (int side = 0; side < 2; side++)
            skin.AddCrowd(true, side * 144, 0, 144, 14, layer, 1, side, wave,
                Enumerable.Range(0, 5).Select(_ => new[] { 4, 4 }).ToArray(),
                (r, f) => Enumerable.Repeat((byte)(0x11 + r * 2 + f), 336).ToArray());
        return skin;
    }

    [Theory]
    [InlineData(true, 64, 48, 6)]
    [InlineData(false, 128, 40, 4)]
    [InlineData(false, 8, 8, 1)]
    [InlineData(true, 8, 8, 12)]
    public void ClothPinsEndsRevealsLiveLayerAndLoops(bool flag, int width, int height, int amplitude)
    {
        var skin = new StadiumSkin(new byte[StadiumSkin.PitchSize], new byte[StadiumSkin.StandSize], new byte[6], 0);
        var owners = new byte[StadiumSkin.StandSize];
        owners[3 * 512 + 3] = 4;
        var source = Enumerable.Repeat((byte)0x25, width * height).ToArray();
        skin.AddCloth(true, 0, 0, width, height, owners, 3, flag, amplitude, 2, new[] { 1 }, _ => source);
        Array.Clear(owners);
        Array.Clear(source);
        byte At(int x, int y) => skin.StandPixel(x, y, 7, 0x30);
        int CountAt(int x) => Enumerable.Range(0, height).Count(y => At(x, y) == 0x24);
        int Top(int x) => Enumerable.Range(0, height).First(y => At(x, y) == 0x24);
        var offsets = new HashSet<int>();
        int moving = flag ? width - 1 : width / 2;
        Assert.True(skin.ShowCloth(0));
        Assert.False(skin.ShowCloth(1));
        int left = Top(flag ? Math.Max(1, width / 32) : 0), right = Top(width - 1), first = Top(moving);
        for (int tick = 0; tick <= 32; tick++)
        {
            skin.ShowCloth(tick);
            Assert.Equal(7, At(3, 3));
            Assert.Equal(7, At(moving, height));
            Assert.Equal(left, Top(flag ? Math.Max(1, width / 32) : 0));
            if (flag) Assert.Equal(height, CountAt(0));
            else Assert.Equal(right, Top(width - 1));
            Assert.Equal(flag ? height * 2 / 3 : height - 2 * amplitude, CountAt(moving));
            offsets.Add(Top(moving));
        }
        Assert.True(offsets.Count > 1);
        Assert.Equal(first, Top(moving));
    }

    [Fact]
    public void ClothRevealsTheChangingCrowdAndProtectsScoreboard()
    {
        var skin = FanSections(false);
        var owners = new byte[StadiumSkin.StandSize];
        Array.Fill(owners, (byte)1);
        skin.AddCloth(true, 0, 0, 32, 14, owners, 2, false, 3, 1, new[] { 1 },
            _ => Enumerable.Repeat((byte)0x22, 32 * 14).ToArray());
        skin.AddCloth(true, 288, 32, 32, 14, owners, 3, true, 2, 1, new[] { 1 },
            _ => Enumerable.Repeat((byte)0x22, 32 * 14).ToArray());
        var seen = new HashSet<byte>();
        for (int i = 0; i < 32; i++)
        {
            skin.ShowCrowd(StadiumSkin.Reaction.Idle, 0, i);
            skin.ShowCloth(i);
            seen.Add(skin.StandPixel(16, 2, 1, 0x30));
            Assert.Equal(7, skin.StandPixel(288, 35, 7, 0x30));
        }
        Assert.Equal(new byte[] { 0x10, 0x11, 0x21 }, seen.OrderBy(v => v));
    }

    [Fact]
    public void PitchClothChangesPagesEvenWhenPhaseIsUnchanged()
    {
        var owners = new byte[StadiumSkin.PitchSize];
        var skin = new StadiumSkin(owners, new byte[StadiumSkin.StandSize], new byte[6], 0);
        int calls = 0;
        skin.AddCloth(false, 5, 5, 32, 12, owners, 1, false, 2, 3, new[] { 1, 2 },
            i => { calls++; return Enumerable.Repeat((byte)(0x21 + i), 384).ToArray(); });
        for (int i = 0; i <= 180; i++)
        {
            skin.TickBoards();
            Assert.Equal(i >= 60 && i < 180 ? 0x21 : 0x20, skin.FieldPixel(5, 8, 0, 2, 0x30, 0, 0));
        }
        skin.ShowCloth(0);
        Assert.True(skin.ShowCloth(96));
        Assert.Equal(0x11, skin.FieldPixel(5, 8, 0, 2, 0x20, 0, 0));
        Assert.Equal(2, calls);
    }

    [Fact]
    public void WaveUsesColumnPhaseAndHonoursCoveredPixels()
    {
        var skin = FanSections(true);
        Assert.True(skin.ShowCrowd(StadiumSkin.Reaction.Goal, 0, 0));
        Assert.False(skin.ShowCrowd(StadiumSkin.Reaction.Goal, 0, 0));
        Assert.Equal(0x12, skin.StandPixel(0, 0, 1, 0x30));
        Assert.Equal(0x13, skin.StandPixel(12, 0, 1, 0x30));
        Assert.Equal(0x29, skin.StandPixel(3, 0, 1, 0x30));
        skin.ShowCrowd(StadiumSkin.Reaction.Goal, 0, 4, still: true);
        Assert.Equal(0x13, skin.StandPixel(0, 0, 1, 0x30));
        Assert.Equal(0x13, skin.StandPixel(12, 0, 1, 0x30));
        Assert.Equal(0x19, skin.StandPixel(144, 0, 1, 0x30));
        skin.ShowCrowd(StadiumSkin.Reaction.Goal, 0, 8);
        Assert.Equal(0x12, skin.StandPixel(0, 0, 1, 0x30));
    }

    [Fact]
    public void ReactionsFollowShotFactsScoringSideAndFinalScore()
    {
        var skin = FanSections(false);
        var ram = new byte[2048];
        ram[0x59] = 2;
        ram[0x465] = 4;
        void Event(params MatchFact[] facts) => skin.ObserveCrowd(ram, facts);
        void Check(int home, int away)
        {
            skin.TickCrowd(ram);
            Assert.Equal(home, (skin.StandPixel(0, 0, 0, 0x30) - 0x10) / 2);
            Assert.Equal(away, (skin.StandPixel(144, 0, 0, 0x30) - 0x10) / 2);
        }
        Check(0, 0);
        Event(new MatchFact(MatchAction.ThrowIn, 2));
        Check(0, 0);
        Event(new MatchFact(MatchAction.Shot, 3), new MatchFact(MatchAction.Contact, 10), new MatchFact(MatchAction.Corner, 3));
        Check(0, 0);
        Event(new MatchFact(MatchAction.Shot, 2));
        Event(new MatchFact(MatchAction.Frame, 2));
        for (int i = 0; i < 120; i++) Check(2, 1);
        Check(0, 0);
        Event(new MatchFact(MatchAction.Goal, 2, 1));
        ram[0x59] = 5;
        for (int i = 0; i < 180; i++) Check(4, 1);
        ram[0x59] = 8;
        Check(0, 0);
        ram[0x59] = 10;
        ram[0x52E] = 0x10;
        ram[0x52F] = 9;
        Check(3, 4);
        ram[0x52F] = 0x11;
        Check(4, 3);
        ram[0x59] = 12;
        Check(0, 0);
    }

    [Fact]
    public void TileOverridesRespectPageFadePaintAndScoreboard()
    {
        int at = StadiumArt.AtlasIndex(255, 3, 7, 7);
        Assert.Equal(65535, at);
        byte[] tiles = new byte[65536], paint = new byte[StadiumSkin.StandSize];
        tiles[at] = 0x24;
        paint[0] = 0x27;
        var skin = new StadiumSkin(new byte[StadiumSkin.PitchSize], paint, new byte[6], 0, tiles);
        tiles[at] = 0;
        Assert.Equal(0x26, skin.StandPixel(0, 0, 9, 0x30, at));
        Assert.Equal(0x23, skin.StandPixel(8, 0, 9, 0x30, at));
        Assert.Equal(0x13, skin.StandPixel(8, 0, 9, 0x20, at));
        Assert.Equal(9, skin.StandPixel(8, 0, 9, 0x30, StadiumArt.AtlasIndex(255, 2, 7, 7)));
        Assert.Equal(9, skin.StandPixel(288, 32, 9, 0x30, at));
    }

    [Fact]
    public void BoardsAdvanceEverySixtyPresentedFramesAndLoopIndependently()
    {
        var field = new byte[StadiumSkin.PitchSize];
        var stands = new byte[StadiumSkin.StandSize];
        var skin = new StadiumSkin(field, stands, new byte[6], 0);
        field[0] = 1;
        stands[0] = 2;
        skin.AddBoard(false, 0, 0, 1, 1, field, 1, new[] { 1, 2 }, i => new[] { (byte)(11 + i) });
        skin.AddBoard(true, 0, 0, 1, 1, stands, 2, new[] { 2, 2 }, i => new[] { (byte)(21 + i) });
        for (int i = 0; i < 721; i++)
        {
            skin.TickBoards();
            Assert.Equal(i / 60 % 3 == 0 ? 10 : 11, skin.FieldPixel(0, 0, 0, 0, 0x30, 0, 0));
            Assert.Equal(i / 60 % 4 < 2 ? 20 : 21, skin.StandPixel(0, 0, 0, 0x30));
        }
    }

    [Fact]
    public void SwitchingKeepsOverlaysFadeAndScoreboardAndNeverRerenders()
    {
        var stands = new byte[StadiumSkin.StandSize];
        int start = 32 * 512 + 286;
        stands[start + 1] = 11;
        var skin = new StadiumSkin(new byte[StadiumSkin.PitchSize], stands, new byte[6], 0);
        var owners = new byte[stands.Length];
        owners[start] = owners[start + 2] = 1;
        int renders = 0;
        skin.AddBoard(true, 286, 32, 3, 1, owners, 1, new[] { 1, 2 }, i =>
        {
            renders++;
            return new byte[] { (byte)(0x21 + i), 4, 5 };
        });
        for (long second = 0; second < 16; second++)
        {
            skin.ShowBoards(second);
            Assert.Equal(second % 3 == 0 ? 0x10 : 0x11, skin.StandPixel(286, 32, 0, 0x20));
            Assert.Equal(10, skin.StandPixel(287, 32, 0, 0x30));
            Assert.Equal(7, skin.StandPixel(288, 32, 7, 0x30));
        }
        Assert.Equal(2, renders);
    }

    [Fact]
    public void PatternPaintFadeWrapAndProtectedScoreboard()
    {
        var field = new byte[StadiumSkin.PitchSize];
        var stands = new byte[StadiumSkin.StandSize];
        field[0] = 0x32;
        Array.Fill(stands, (byte)0x23);
        var skin = new StadiumSkin(field, stands, new byte[] { 2, 3, 4, 5, 6, 7 }, 2);
        field[0] = 0;
        byte At(int x, int y, int slot) => skin.FieldPixel(x, y, slot, 10, 0x30, 0, 0);
        Assert.Equal(0x31, At(0, 0, 0));
        Assert.Equal(1, At(32, 32, 0));
        Assert.Equal(2, At(32, 0, 0));
        Assert.Equal(3, At(32, 0, 1));
        Assert.Equal(4, At(32, 0, 14));
        Assert.Equal(10, At(32, 0, 6));
        Assert.Equal(0x12, skin.StandPixel(0, -1, 0, 0x20));
        Assert.Equal(0x0F, skin.StandPixel(0, 240, 0, 0x0F));
        Assert.Equal(0x22, skin.StandPixel(287, 32, 0, 0x30));
        Assert.Equal(9, skin.StandPixel(512 + 288, 32, 9, 0x30));
        Assert.Equal(9, skin.StandPixel(479, 143, 9, 0x30));
    }

    [SkippableTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void GoalCutawayShowsConfettiOnlyForTheScoringTeam(int side)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var chr = LocalAssets.Rom!.Chr;
        var rom = new ClassicPrgRom(LocalAssets.Rom.Prg, chr);
        var config = new MatchConfig(1, 0);
        var ram = MatchStarter.Start(config, rom, 0x2468).Ram.ToArray();
        var skin = new StadiumSkin(new byte[StadiumSkin.PitchSize], new byte[StadiumSkin.StandSize], new byte[6], 0);
        skin.AddEffect(true, 0, 0, 288, 144, new byte[StadiumSkin.StandSize], 1,
            StadiumSkin.Decoration.Confetti, 0x24, 0x24, side, 5, 10, false);
        var p = new ClassicPresentation(chr) { Field = new FieldLayer(), StadiumSkin = skin, Sprites = new SpriteLayer() };
        p.InterruptsFromState(ram);
        p.StepState.ViewRule = ClassicViewRule.Wide;
        p.StepState.Rules = new MatchRules(config);
        var pads = new byte[4];
        var pixels = new byte[ModernView.WideWidth * ModernView.WideHeight];
        int visible = 0, shown = 0;
        for (int step = 0; step < 72 && shown < 45; step++)
        {
            if (step == 18)
            {
                ram[0x52A] = ram[0x52E] = 1;
                ram[0x59] = 4;
            }
            p.Step(ram, rom, pads, frame =>
            {
                if (!p.StadiumRendered || ram[0x59] != 5 || p.State.Palette[1] != 0x30) return;
                shown++;
                ModernView.Compose(p, frame, pixels);
                if (pixels.Count(c => c == 0x23) >= 30) visible++;
            });
        }
        Assert.True(shown >= 15);
        Assert.True(side == 0 ? visible >= 5 : visible == 0, $"Confetti visible on {visible}/{shown} frames for side {side}");
    }

    [SkippableFact]
    public void LivePitchChangesButQuietResimulationDoesNotAdvanceTheBoard()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var chr = LocalAssets.Rom!.Chr;
        var rom = new ClassicPrgRom(LocalAssets.Rom.Prg, chr);
        var config = new MatchConfig(1, 0);
        var ram = MatchStarter.Start(config, rom, 0x2468).Ram.ToArray();
        var skin = new StadiumSkin(new byte[StadiumSkin.PitchSize], new byte[StadiumSkin.StandSize], new byte[6], 0);
        var owners = new byte[StadiumSkin.PitchSize];
        Array.Fill(owners, (byte)1);
        skin.AddBoard(false, 0, 176, 1024, 32, owners, 1, new[] { 1, 1 },
            i => Enumerable.Repeat((byte)(0x24 + i), 1024 * 32).ToArray());
        skin.AddAnimation(false, 0, 144, 1024, 24, owners, 2, 1, 1, [15, 15], StadiumSkin.Playback.Loop,
            StadiumSkin.Activation.Always, i => new byte[] { (byte)(0x26 + i) });
        var p = new ClassicPresentation(chr) { Field = new FieldLayer(), StadiumSkin = skin };
        p.InterruptsFromState(ram);
        p.StepState.Rules = new MatchRules(config);
        var pads = new byte[4];
        int visible = 0;
        bool first = false, second = false;
        for (int step = 0; step < 60 && visible < 115; step++)
        {
            p.Quiet = step >= 15 && step < 25;
            p.Step(ram, rom, pads, _ =>
            {
                if (visible >= 40 && p.FieldViewRendered && p.State.Palette[13] == 0x30)
                {
                    byte ink = (byte)(0x23 + visible / 60 % 2);
                    Assert.True(p.FieldPixels.Count(c => c == ink) > 4000, $"Board missing at shown frame {visible}");
                    byte animation = (byte)(0x25 + visible / 15 % 2);
                    Assert.True(p.FieldPixels.Count(c => c == animation) > 2500, $"Clip missing at shown frame {visible}");
                    first |= visible < 60;
                    second |= visible >= 60;
                }
                visible++;
            });
        }
        Assert.True(first && second);
        Assert.True(p.Frames > visible);
    }

    [SkippableTheory]
    [InlineData(FieldSurface.Grass)]
    [InlineData(FieldSurface.Ground)]
    [InlineData(FieldSurface.Sand)]
    public void PreviewWaitsForBreakPalette(FieldSurface surface)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var chr = LocalAssets.Rom!.Chr;
        var preview = new StadiumPreview(new ClassicPrgRom(LocalAssets.Rom.Prg, chr), chr, null, surface);
        var skin = new StadiumSkin(new byte[StadiumSkin.PitchSize], new byte[StadiumSkin.StandSize], new byte[6], 0);
        var pixels = new byte[StadiumSkin.PitchSize];
        preview.Render(skin, false, pixels);
        Assert.True(pixels.Distinct().Count() >= 3);
        preview.Render(skin, true, pixels);
        for (int i = 0; i < StadiumSkin.StandSize; i++)
            Assert.Equal(pixels[i], preview.Atlas[preview.TileAt(i % 512, i / 512)]);
        Assert.True(pixels.Take(StadiumSkin.StandSize).Count(c => c == 0x0F) > 10000);
    }

    [SkippableTheory]
    [InlineData(ClassicViewRule.Classic)]
    [InlineData(ClassicViewRule.Wide)]
    [InlineData(ClassicViewRule.Fill)]
    [InlineData(ClassicViewRule.Wide, true)]
    public void PitchAndBreakChangeOnlyPixels(ClassicViewRule rule, bool tilesOnly = false)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var chr = LocalAssets.Rom!.Chr;
        var rom = new ClassicPrgRom(LocalAssets.Rom.Prg, chr);
        var config = new MatchConfig(1, 0);
        var first = MatchStarter.Start(config, rom, 0x2468).Ram.ToArray();
        var second = first.ToArray();
        var pads = new byte[4];
        var field = new byte[StadiumSkin.PitchSize];
        var stands = new byte[StadiumSkin.StandSize];
        Array.Fill(field, (byte)0x24);
        var tiles = new byte[65536];
        Array.Fill(tilesOnly ? tiles : stands, (byte)0x25);
        ClassicPresentation Create(StadiumSkin? skin)
        {
            var p = new ClassicPresentation(chr) { StadiumSkin = skin, Field = new FieldLayer(), Sprites = new SpriteLayer() };
            p.InterruptsFromState(first);
            p.StepState.ViewRule = rule;
            p.StepState.Rules = new MatchRules(config);
            return p;
        }
        var original = Create(null);
        var edited = Create(new StadiumSkin(field, stands, new byte[6], 0, tiles));
        int width = rule == ClassicViewRule.Classic ? ModernView.ClassicWidth : ModernView.WideWidth;
        int height = rule == ClassicViewRule.Classic ? ModernView.ClassicHeight : ModernView.WideHeight;
        var canvas = new byte[width * height];
        bool pitch = false, half = false;
        for (int step = 0; step < 34; step++)
        {
            if (step == 18) first[0x59] = second[0x59] = 7;
            original.Step(first, rom, pads, _ => { });
            edited.Step(second, rom, pads, frame =>
            {
                if (rule == ClassicViewRule.Fill) ModernView.Compose(edited, frame, canvas, width, height, null);
                else ModernView.Compose(edited, frame, canvas);
                if (edited.FieldViewRendered && canvas.Count(c => c == 0x23) > 15000) pitch = true;
                if (edited.StadiumRendered && canvas.Count(c => c == 0x24) > 15000) half = true;
            });
            Assert.True(first.AsSpan().SequenceEqual(second));
            Assert.True(original.FieldOpaque.AsSpan().SequenceEqual(edited.FieldOpaque));
        }
        Assert.True(pitch, "Modified field did not reach the composed frame");
        Assert.True(half, "Modified stands did not reach the break");
    }
}
