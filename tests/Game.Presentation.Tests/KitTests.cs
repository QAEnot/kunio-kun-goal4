using Kunio.Game.Content.Kits;
using Kunio.Game.Core;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E16.a: the kit model and the per-object colours of the modern view.</summary>
public sealed class KitTests(ITestOutputHelper output)
{
    // A system palette whose colours are all different (the test compares RGB as well as indices).
    private static byte[] SystemPalette()
    {
        var palette = new byte[192];
        for (int i = 0; i < 192; i++) palette[i] = (byte)(i * 7 + 3);
        return palette;
    }

    [Fact]
    public void KitModelKeepsRolesAndPackNamesMatchTheRoles()
    {
        Assert.True(Kit.Original.IsOriginal);
        Kit kit = Kit.Original.With(KitRole.Shirt, KitColour.Rgb(1, 2, 3)).With(KitRole.Socks, KitColour.Nes(0x16));
        Assert.False(kit.IsOriginal);
        Assert.True(Kit.Original.IsOriginal);                               // With copies
        Assert.Equal(KitColour.Rgb(1, 2, 3), kit[KitRole.Shirt]);
        Assert.Equal(KitColour.Nes(0x16), kit[KitRole.Socks]);
        Assert.True(kit[KitRole.Skin].IsDefault);
        Assert.Throws<ArgumentOutOfRangeException>(() => KitColour.Nes(0x40));

        string[] names = Enum.GetNames<KitRole>();
        Assert.Equal(Kit.Roles, names.Length);
        Assert.Equal(names.Length, KitFile.Roles.Count);
        for (int i = 0; i < names.Length; i++)
            Assert.Equal(names[i], char.ToUpperInvariant(KitFile.Roles[i][0]) + KitFile.Roles[i][1..]);
        Assert.Equal((int)KitRole.Socks, names.Length - 1);
    }

    [Fact]
    public void DarkerIsTheNesColourARowDarker()
    {
        Assert.Equal(0x06, SpritePalettes.Darker(0x16));
        Assert.Equal(0x10, SpritePalettes.Darker(0x30));
        Assert.Equal(0x10, SpritePalettes.Darker(0x20));
        Assert.Equal(0x05, SpritePalettes.Darker(0x05));
        Assert.Equal(0x1D, SpritePalettes.Darker(0x1D));
    }

    /// <summary>Default kits give the modern view's frames of before, index for index, in 16:9 and 4:3; the T358 kit slots 3-6 keep
    /// E16.c's colours; a team's own kit changes only that team's players.</summary>
    [SkippableTheory]
    [InlineData(ClassicViewRule.Wide)]
    [InlineData(ClassicViewRule.Classic)]
    public void DefaultKitsArePixelIdenticalAndAKitColoursOnlyItsTeam(ClassicViewRule rule)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var options = new ClassicMatchOptions(0, 11, 0x20, 1, 0x2525, new ClassicMatchEnvironment(0, 1, 0x50, 0, 1, 0, 0, 0));
        byte[] start = ClassicMatch.NewMatch(rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray();
        byte[] system = SystemPalette();

        var plain = new Run(rom, start, rule, null);
        var defaults = new Run(rom, start, rule, new SpritePalettes(system));
        var custom = new Run(rom, start, rule, new SpritePalettes(system));
        int team0 = SpritePalettes.TeamOf(start, 0), team1 = SpritePalettes.TeamOf(start, 1);
        Assert.NotEqual(team0, team1);
        custom.Palettes!.SetKit(team0, false, Kit.Original.With(KitRole.Shirt, KitColour.Rgb(0x12, 0x34, 0x56)).With(KitRole.Outline, KitColour.Nes(0x16)));
        int shirt = SpritePalettes.ChrIndex(0, 2);

        var random = new Random(9);
        byte[] pads = new byte[4];
        int frames = 0, changed = 0, shirtPixels = 0, outlinePixels = 0;
        for (int step = 0; step < 1200; step++)
        {
            if (random.Next(4) == 0) pads[0] = (byte)(random.Next(256) & 0xDF);
            List<byte[]> a = plain.Step(pads), b = defaults.Step(pads), c = custom.Step(pads);
            Assert.Equal(a.Count, b.Count);
            Assert.Equal(a.Count, c.Count);
            for (int f = 0; f < a.Count; f++)
            {
                Assert.True(a[f].AsSpan().SequenceEqual(b[f]), $"step {step}: default kits changed the frame");
                frames++;
                for (int i = 0; i < a[f].Length; i++)
                {
                    if (a[f][i] == c[f][i]) continue;
                    changed++;
                    if (c[f][i] == shirt) shirtPixels++;
                    else if (c[f][i] == 0x16) outlinePixels++;
                    else Assert.Fail($"step {step}: pixel {i} became {c[f][i]:X2} (was {a[f][i]:X2})");
                }
            }

            if (!T358Players.InPlay(defaults.Ram)) continue;
            // E16.c's kit slots: shirt and shorts in colour 2 of the object's palette, the dark shade a row darker (the tables resolved
            // again on the state after the step: the runs resolved them inside it, with that moment's PPU palette).
            var probe = new SpritePalettes(system);
            probe.Update(defaults.Ram, rom, defaults.Presentation.State);
            var probeCustom = new SpritePalettes(system);
            probeCustom.SetKit(team0, false, custom.Palettes!.KitOf(team0, false));
            probeCustom.Update(custom.Ram, rom, custom.Presentation.State);
            for (int o = 0; o < SpritePalettes.Objects; o++)
            {
                int palette = ClassicCpuSpace.Read(defaults.Ram, rom, 0x83BC + o, 4) & 3;
                byte kit = defaults.Presentation.State.PaletteColor(0x10 + palette * 4 + 2);
                ReadOnlySpan<byte> row = probe.Colours.Slice(o * 48, 48);
                for (int k = 0; k < 4; k++)
                {
                    int nes = (k % 2 == 0 ? kit : SpritePalettes.Darker(kit)) * 3;
                    Assert.True(row.Slice(9 + 3 * k, 3).SequenceEqual(system.AsSpan(nes, 3)), $"object {o} slot {3 + k}");
                }
            }
            Assert.True(probeCustom.Colours.Slice((shirt - SpritePalettes.FirstColour) * 3, 3).SequenceEqual(new byte[] { 0x12, 0x34, 0x56 }));
            ReadOnlySpan<byte> own = probeCustom.Colours.Slice(0, 48);  // object 0 (team 0): the RGB shirt and its 5/8 shade
            Assert.True(own.Slice(9, 6).SequenceEqual(new byte[] { 0x12, 0x34, 0x56, 0x12 * 5 / 8, 0x34 * 5 / 8, 0x56 * 5 / 8 }));
        }

        output.WriteLine($"{rule}: {plain.Presentation.FieldViewWidth} px wide, {frames} field frames, {changed} pixels recoloured ({shirtPixels} shirt, {outlinePixels} outline)");
        Assert.True(frames > 1000);
        Assert.True(shirtPixels > 0);
        Assert.True(outlinePixels > 0);
    }

    private sealed class Run
    {
        private readonly ClassicPrgRom _rom;

        public Run(ClassicPrgRom rom, byte[] start, ClassicViewRule rule, SpritePalettes? palettes)
        {
            _rom = rom;
            Ram = (byte[])start.Clone();
            Palettes = palettes;
            Presentation = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer { Palettes = palettes } };
            Presentation.StepState.ViewRule = rule;
            Presentation.InterruptsFromState(Ram);
        }

        public byte[] Ram { get; }
        public SpritePalettes? Palettes { get; }
        public ClassicPresentation Presentation { get; }

        /// <summary>One step; the field views of its frames.</summary>
        public List<byte[]> Step(byte[] pads)
        {
            var views = new List<byte[]>();
            Presentation.Step(Ram, _rom, pads, _ =>
            {
                if (Presentation.FieldViewRendered) views.Add((byte[])Presentation.ViewPixels.Clone());
            });
            return views;
        }
    }
}
