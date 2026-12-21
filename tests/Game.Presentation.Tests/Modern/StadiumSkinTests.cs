using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests;

public sealed class StadiumSkinTests
{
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
        Assert.True(pixels.Take(StadiumSkin.StandSize).Count(c => c == 0x0F) > 10000);
    }

    [SkippableTheory]
    [InlineData(ClassicViewRule.Classic)]
    [InlineData(ClassicViewRule.Wide)]
    [InlineData(ClassicViewRule.Fill)]
    public void PitchAndBreakChangeOnlyPixels(ClassicViewRule rule)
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
        Array.Fill(stands, (byte)0x25);
        ClassicPresentation Create(StadiumSkin? skin)
        {
            var p = new ClassicPresentation(chr) { StadiumSkin = skin, Field = new FieldLayer(), Sprites = new SpriteLayer() };
            p.InterruptsFromState(first);
            p.StepState.ViewRule = rule;
            p.StepState.Rules = new MatchRules(config);
            return p;
        }
        var original = Create(null);
        var edited = Create(new StadiumSkin(field, stands, new byte[6], 0));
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
