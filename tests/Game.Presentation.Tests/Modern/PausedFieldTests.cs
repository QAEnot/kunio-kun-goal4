using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests;

public class PausedFieldTests
{
    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void LocalNumberTracksTheDrawnStepWithOrWithoutInterpolation(bool smooth)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(1, 0);
        var start = MatchStarter.Start(config, rom, 0x2468);
        var view = new ClassicPresentation(LocalAssets.Rom.Chr)
        {
            Field = new FieldLayer(), Sprites = new SpriteLayer(), SmoothMotion = smooth, SmoothCamera = true
        };
        view.StepState.Rules = new MatchRules(config);
        view.LocalFieldSize = (WideView.Width, WideView.FieldLines);
        view.StepState.ViewRule = ClassicViewRule.Wide;
        var hud = new Hud(_ => new byte[8], new HudLabels());
        start.PadHumans.CopyTo(hud.PadHumans);
        ModernView.Attach(view, hud);
        byte[] ram = start.Ram.ToArray(), pads = new byte[4];
        view.InterruptsFromState(ram);
        int checkedFrames = 0;
        for (int step = 0; step < 100; step++)
        {
            byte[] before = ram.ToArray();
            pads[0] = ram[0x59] == 2 ? (byte)1 : (byte)(step % 2 == 0 ? 0x80 : 0);
            view.Step(ram, rom, pads, null);
            if (ram[0x59] != 2 || before[0x59] != 2 || ram[0x314] == before[0x314]) continue;
            byte[] pose = smooth ? ram : before;
            int x = (pose[0x314] | pose[0x327] << 8) - view.FieldViewX;
            int y = (pose[0x34D] | pose[0x360] << 8) - view.FieldViewY - pose[0x386] + pose[0xF5];
            if (x < 4 || x >= WideView.Width - 4 || y < 50 || y >= ClassicPresentation.FieldLines) continue;
            if (view.Sprites.Parts.Any(p => p.Owner > 0 && Math.Abs(p.X + ram[0xEC] + (ram[0xED] << 8) - view.FieldViewX - x) < 12 &&
                p.Y < y - 40 && p.Y > y - 68)) continue;
            for (int row = 0; row < 5; row++)
                for (int col = 0; col < 3; col++)
                    Assert.Equal((Hud.TinyDigits[1][row] & (4 >> col)) != 0,
                        view.ViewPixels[(y - 47 + row) * WideView.Width + x - 1 + col] == Hud.Text);
            checkedFrames++;
        }
        Assert.True(checkedFrames > 5);
    }

    [SkippableTheory]
    [InlineData(false, 2)]
    [InlineData(true, 2)]
    [InlineData(false, 6)]
    [InlineData(true, 6)]
    public void PausedFieldRebuildsEvenAfterAQuietStepWithoutAPreviousList(bool smooth, byte screen)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(1, 0);
        var start = MatchStarter.Start(config, rom, 0x2468);
        var view = new ClassicPresentation(LocalAssets.Rom.Chr)
        {
            Field = new FieldLayer(), Sprites = new SpriteLayer(), SmoothMotion = smooth, SmoothCamera = smooth
        };
        view.StepState.Rules = MatchRules.ForNetplay(config);
        view.LocalFieldSize = (WideView.Width, WideView.FieldLines);
        view.StepState.ViewRule = ClassicViewRule.Wide;
        byte[] ram = start.Ram.ToArray(), pads = new byte[4];
        view.InterruptsFromState(ram);
        for (int i = 0; i < 160 && ram[0x59] != 2; i++)
        {
            pads[0] = (byte)(i % 2 == 0 ? 0x80 : 0);
            view.Step(ram, rom, pads, null);
        }
        Assert.Equal(2, ram[0x59]);
        ram[0x59] = screen;
        if (screen == 6) ram[0x5C] = 0x44;
        pads[0] = 0x10;
        view.Quiet = true;
        view.Step(ram, rom, pads, null);
        Assert.NotEqual(0, view.StepState.Pause);
        view.Quiet = false;
        view.Sprites = new SpriteLayer();
        SpritePart[]? frozen = null;
        for (int i = 0; i < PauseFlow.CountdownSteps + 2; i++)
        {
            pads[0] = (byte)(i == 2 ? 0x10 : 0);
            view.Step(ram, rom, pads, null);
            Assert.NotEqual(0, view.StepState.Pause);
            Assert.True(view.FieldViewRendered);
            Assert.Contains(view.Sprites.Parts, p => p.Owner >= 0);
            Assert.False(view.ViewPixels.AsSpan().SequenceEqual(view.FieldPixels));
            frozen ??= view.Sprites.Parts.ToArray();
            Assert.Equal(frozen, view.Sprites.Parts);
        }
    }
}
