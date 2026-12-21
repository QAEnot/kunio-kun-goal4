using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests;

public sealed class StadiumSkinTests
{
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
