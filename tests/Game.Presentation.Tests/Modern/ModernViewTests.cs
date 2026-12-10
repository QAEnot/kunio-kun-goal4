using Kunio.Game.Core;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E11.d: the 416 × 234 (16:9) and 256 × 240 (4:3) frames.</summary>
public sealed class ModernViewTests(ITestOutputHelper output)
{
    [SkippableTheory]
    [InlineData(ClassicViewRule.Wide, 0)]
    [InlineData(ClassicViewRule.Wide, 2)]
    [InlineData(ClassicViewRule.Classic, 0)]
    [InlineData(ClassicViewRule.Classic, 2)]
    public void ComposesFieldHudAndOtherScreens(ClassicViewRule rule, int rain)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var options = new ClassicMatchOptions(0, 11, 0x20, 1, 0x2525, new ClassicMatchEnvironment(0, 1, 0x50, rain, 1, 0, 0, 0));
        byte[] ram = ClassicMatch.NewMatch(rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray();
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer() };
        p.StepState.ViewRule = rule;
        p.InterruptsFromState(ram);
        int width = ModernView.Width(rule), height = ModernView.Height(rule), side = (width - 256) / 2;
        var canvas = new byte[width * height];
        string? folder = Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
        string palettePath = Path.Combine(LocalAssets.RepositoryRoot, "artifacts", "packs", "classic", "palette", "nes.pal");
        byte[]? palette = folder != null && File.Exists(palettePath) ? File.ReadAllBytes(palettePath) : null;
        if (palette != null) Directory.CreateDirectory(folder!);
        var random = new Random(5);
        byte[] pads = new byte[4];
        int fieldFrames = 0, otherFrames = 0, shots = 0;
        long frames = 0;
        for (int step = 0; step < 2500; step++)
        {
            if (random.Next(4) == 0) pads[0] = (byte)(random.Next(256) & 0xDF);
            p.Step(ram, rom, pads, frame =>
            {
                frames++;
                ModernView.Compose(p, frame, canvas);
                if (p.FieldViewRendered)
                {
                    fieldFrames++;
                    for (int y = 0; y < ClassicPresentation.FieldLines; y++)
                        Assert.True(canvas.AsSpan(y * width, width).SequenceEqual(p.ViewPixels.AsSpan(y * width, width)));
                    for (int y = ClassicPresentation.FieldLines; y < height; y++)
                        Assert.True(canvas.AsSpan(y * width + side, 256).SequenceEqual(frame.Pixels.AsSpan(y * 256, 256)));
                }
                else
                {
                    otherFrames++;
                    int top = rule == ClassicViewRule.Wide ? ModernView.PillarboxTop : 0;
                    int skip = rule == ClassicViewRule.Wide && p.StadiumRendered ? 8 : 0;   // E22.c: the stadium's name table under the hidden 8 pixels
                    for (int y = 0; y < height; y++)
                        Assert.True(canvas.AsSpan(y * width + side + skip, 256 - skip).SequenceEqual(frame.Pixels.AsSpan((y + top) * 256 + skip, 256 - skip)));
                }
                if (palette != null && frames % 700 == 350)
                    StartScreenshots.SavePng(canvas, width, height, palette, Path.Combine(folder!, $"e11d-{rule}-rain{rain}-{shots++:D2}-{ram[0x58]:X2}-{ram[0x59]:X2}.png"));
            });
        }
        output.WriteLine($"{rule} rain {rain}: {width}x{height}, {fieldFrames} field frames, {otherFrames} other frames, {shots} screenshots");
        Assert.True(fieldFrames > 1000);
        Assert.True(otherFrames > 0);
    }
}
