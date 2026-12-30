using System.Diagnostics;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Port;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

public sealed class FieldViewportTests(ITestOutputHelper output)
{
    private static PpuState State(byte[] chr)
    {
        new Random(7531).NextBytes(chr);
        var state = new PpuState(chr);
        for (byte i = 0; i < state.Palette.Length; i++) state.Palette[i] = (byte)(i + 1);
        return state;
    }

    private static StadiumSkin Skin() => new(new byte[StadiumSkin.PitchSize], new byte[StadiumSkin.StandSize],
        new byte[] { 17, 24, 0, 0, 0, 0 }, 2);

    private static void Compare(FieldLayer field, PpuState state, int x, int y, int width = 63, int height = 41)
    {
        int count = width * height;
        var pixels = new byte[count];
        var priority = new bool[count];
        var expected = new byte[count];
        var opaque = new bool[count];
        field.Render(state, x, y, width, height, expected, opaque);
        field.RenderView(state, x, y, width, height, pixels, priority);
        Assert.True(pixels.AsSpan().SequenceEqual(expected), $"Colour at {x},{y} {width}x{height}");
        Assert.True(priority.AsSpan().SequenceEqual(opaque), $"Opacity at {x},{y} {width}x{height}");
    }

    [Fact]
    public void ScrollingClippingAndCutsPreserveBothLayers()
    {
        var field = new FieldLayer();
        var state = State(new byte[8192]);
        foreach (var skin in new[] { null, Skin() })
        {
            field.Skin = skin;
            foreach (var (x, y) in new[] { (0, 0), (930, 320), (220, 140) })
            {
                foreach (int dx in new[] { -62, -17, -1, 0, 1, 13, 62 })
                foreach (int dy in new[] { -40, -7, -1, 0, 1, 9, 40 })
                {
                    Compare(field, state, x, y);
                    Compare(field, state, x + dx, y + dy);
                }
            }
            Compare(field, state, 921, 329, 125, 68);
            Compare(field, state, 922, 330, 68, 125);
            Compare(field, state, 923, 331, 1, 1);
        }
    }

    [Fact]
    public void NewPatternsPaletteAndLiveArtworkTakeEffectOnTheSameFrame()
    {
        var field = new FieldLayer();
        var chr = new byte[8192];
        var state = State(chr);
        void Check() => Compare(field, state, 0, 0);
        Check();
        state.Palette[1] = 0x31;
        Check();
        state.Mask = 1;
        Check();
        state.Mask = 0;
        state.ChrBanks[0] = 2;
        Check();
        state.Control = 0x10;
        Check();
        state.BankSelect = 0x80;
        Check();
        chr.AsSpan(state.ChrOffset(0x1000), 16).Clear();
        Check();
        state.Palette[13] = 0x30;
        var skin = Skin();
        field.Skin = skin;
        Check();
        var owners = Enumerable.Repeat((byte)1, StadiumSkin.PitchSize).ToArray();
        skin.AddBoard(false, 0, 0, 8, 8, owners, 1, [1, 1], page =>
            Enumerable.Repeat((byte)(page + 10), 64).ToArray());
        skin.ShowBoards(0);
        Check();
        skin.ShowBoards(1);
        Check();
        skin.AddCrowd(false, 40, 4, 12, 14, owners, 1, 0, false, [[2, 2], [2], [2], [2], [2]],
            (_, frame) => Enumerable.Repeat((byte)(13 + frame), 336).ToArray());
        skin.ShowCrowd(StadiumSkin.Reaction.Idle, 0, 0);
        Check();
        skin.ShowCrowd(StadiumSkin.Reaction.Idle, 0, 2);
        Check();
        skin.AddCloth(false, 20, 12, 16, 16, owners, 1, false, 2, 1, [1], _ => Enumerable.Repeat((byte)7, 256).ToArray());
        for (int i = 0; i < 10; i++)
        {
            skin.ShowCloth(i);
            Check();
        }
        field.Skin = null;
        Check();
    }

    private static (FieldLayer, PpuState) Loaded()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(1, 1);
        var ram = MatchStarter.Start(config, rom, 0x1234).Ram.ToArray();
        var field = new FieldLayer();
        var presentation = new ClassicPresentation(LocalAssets.Rom.Chr) { Field = field };
        presentation.StepState.Rules = new MatchRules(config);
        presentation.InterruptsFromState(ram);
        byte[] pads = new byte[4];
        for (int step = 0; step < 100; step++) presentation.Step(ram, rom, pads, _ => { });
        Assert.True(field.Loaded);
        return (field, presentation.State);
    }

    [SkippableFact]
    public void TileWritesAndColumnRestoresInvalidateTheSavedBackground()
    {
        var (field, state) = Loaded();
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var ram = MatchStarter.Start(new MatchConfig(1, 1, surface: FieldSurface.Sand), rom, 0x1234).Ram.ToArray();
        Compare(field, state, 0, 0);
        field.Load(ram, rom);
        Compare(field, state, 0, 0);
        field.CameraX = 0;
        field.EnterView(0, 256);
        Compare(field, state, 0, 0);
        field.Write(0x2001, (byte)(field.Tile(1, 0) ^ 1), NameTableSource.Footprint, 0);
        Compare(field, state, 0, 0);
        field.Write(0x23C0, 0xAA, NameTableSource.Goal, 0);
        Compare(field, state, 0, 0);
        field.EnterView(320, 256);
        field.EnterView(0, 256);
        Compare(field, state, 0, 0);
    }

    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MeasurePanningField(bool painted)
    {
        var (field, state) = Loaded();
        if (painted) field.Skin = Skin();
        const int width = WideView.Width, height = WideView.FieldLines;
        var pixels = new byte[width * height];
        var opaque = new bool[pixels.Length];
        for (int i = 0; i < 16; i++) Compare(field, state, 245 + i, 50 + i / 3, width, height);
        double Run(bool reuse)
        {
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < 240; i++)
            {
                int x = 225 + i, y = 50 + i / 4;
                if (reuse) field.RenderView(state, x, y, width, height, pixels, opaque);
                else field.Render(state, x, y, width, height, pixels, opaque);
            }
            return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        double[] full = new double[3], scroll = new double[3];
        for (int i = 0; i < full.Length; i++)
        {
            full[i] = Run(false);
            scroll[i] = Run(true);
        }
        Array.Sort(full);
        Array.Sort(scroll);
        output.WriteLine($"240 frames, painted={painted}, full={full[1]:F2} ms, cached={scroll[1]:F2} ms");
        Compare(field, state, 464, 109, width, height);
    }
}
