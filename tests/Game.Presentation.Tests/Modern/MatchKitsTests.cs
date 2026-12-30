using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Modern;

/// <summary>E20.c: the match's kits by side (wire form, side kits in <see cref="SpritePalettes"/>) and the clash rule.</summary>
public sealed class MatchKitsTests(ITestOutputHelper output)
{
    private static readonly Kit Red = Kit.Original.With(KitRole.Shirt, KitColour.Rgb(0xE0, 0x20, 0x20)).With(KitRole.Shorts, KitColour.Nes(0x0F));
    private static readonly Kit Blue = Kit.Original.With(KitRole.Shirt, KitColour.Nes(0x12)).With(KitRole.Socks, KitColour.Rgb(1, 2, 3));

    private static byte[] SystemPalette()
    {
        var p = new byte[192];
        for (int i = 0; i < 64; i++) { p[i * 3] = (byte)(i * 4); p[i * 3 + 1] = (byte)(255 - i * 4); p[i * 3 + 2] = (byte)(i * 2); }
        return p;
    }

    [Fact]
    public void WireFormRoundTripsAndIsCanonical()
    {
        var kits = new MatchKits(Red, Kit.Original, Blue, Red, "away", "retro-2");
        byte[] bytes = kits.ToBytes();
        Assert.Equal(128 + 1 + 4 + 1 + 7, bytes.Length);
        Assert.Equal(130, MatchKits.Original.ToBytes().Length);
        Assert.All(MatchKits.Original.ToBytes().Take(128), b => Assert.Equal(0, b));
        MatchKits back = MatchKits.Read(bytes, out int length);
        Assert.Equal(bytes.Length, length);
        Assert.Equal(bytes, back.ToBytes());
        Assert.Equal(("away", "retro-2"), (back.Name(0), back.Name(1)));
        Assert.Equal(KitColour.Rgb(0xE0, 0x20, 0x20), back.For(0, false)[KitRole.Shirt]);
        Assert.Equal(KitColour.Nes(0x12), back.For(1, false)[KitRole.Shirt]);
        Assert.True(back.For(0, true).IsOriginal);
        // Shirt of side 0 field = role 3: kind 2 then r, g, b.
        Assert.Equal(new byte[] { 2, 0xE0, 0x20, 0x20 }, bytes.AsSpan(3 * 4, 4).ToArray());
        Assert.Equal(new byte[] { 1, 0x12, 0, 0 }, bytes.AsSpan(2 * 32 + 3 * 4, 4).ToArray());

        void Rejects(Action<byte[]> change)
        {
            byte[] b = (byte[])bytes.Clone();
            change(b);
            Assert.Throws<FormatException>(() => MatchKits.Read(b, out _));
        }
        Rejects(b => b[0] = 3);                                   // unknown kind
        Rejects(b => b[1] = 1);                                   // default with a value
        Rejects(b => { b[0] = 1; b[1] = 0x40; });                 // NES index above $3F
        Rejects(b => { b[0] = 1; b[2] = 1; });                    // NES with padding
        Rejects(b => b[128] = 17);                                // name too long
        Rejects(b => b[129] = (byte)'A');                         // not a-z 0-9 -
        Assert.Throws<FormatException>(() => MatchKits.Read(bytes.AsSpan(0, 129), out _));
        Assert.Throws<FormatException>(() => MatchKits.Read(bytes.AsSpan(0, bytes.Length - 1), out _));
        Assert.Throws<ArgumentException>(() => new MatchKits(Red, Red, Red, Red, "Away"));
    }

    /// <summary>The original's sprite palettes through 05:BDD6 and 07:D1B7 equal the live PPU palettes 1 (side 0) and 2 (side 1) in a match.</summary>
    [SkippableFact]
    public void PaletteColoursMatchTheLivePpuPalette()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        int checkedPairs = 0;
        foreach ((int a, int b) in new[] { (0, 2), (2, 0), (0, 3), (5, 0), (0, 9), (13, 0), (0, 7) })
        {
            var options = new ClassicMatchOptions(Teams.EngineTeam(a), Teams.EngineTeam(b), 0x20, 1, 0x2525, new ClassicMatchEnvironment(0, 1, 0x50, 0, 1, 0, 0, 0));
            byte[] ram;
            try { ram = ClassicMatch.NewMatch(rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray(); }
            catch (NotSupportedException) { continue; }                      // not in the original's team choice 05:8CFE
            var p = new ClassicPresentation(LocalAssets.Rom!.Chr);
            p.InterruptsFromState(ram);
            byte[] pads = new byte[4];
            for (int s = 0; s < 300; s++) p.Step(ram, rom, pads, _ => { });
            for (int v = 1; v <= 3; v++)
            {
                Assert.Equal(KitClash.PaletteColour(rom, a, v), p.State.PaletteColor(0x14 + v));
                Assert.Equal(KitClash.PaletteColour(rom, b, v), p.State.PaletteColor(0x18 + v));
            }
            Assert.Equal(KitClash.PaletteNumber(rom, a), ram[0x5AF]);
            Assert.Equal(KitClash.PaletteNumber(rom, b), ram[0x5B0]);
            output.WriteLine($"teams {a}/{b}: palettes {ram[0x5AF]:X2}/{ram[0x5B0]:X2}, shirts {KitClash.PaletteColour(rom, a, 2):X2}/{KitClash.PaletteColour(rom, b, 2):X2}");
            checkedPairs++;
        }
        Assert.True(checkedPairs >= 2, $"only {checkedPairs} pairs in the team choice");
    }

    [SkippableFact]
    public void ClashRule()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        byte[] system = SystemPalette();
        // Original shirts: only the same palette clashes (every team's shirt is $30 in the classic ROM).
        Assert.Equal(KitClash.PaletteColour(rom, 0, 2), KitClash.PaletteColour(rom, 2, 2));
        Assert.False(KitClash.Clash(Kit.Original, 0, Kit.Original, 2, rom, system));
        Assert.True(KitClash.Clash(Kit.Original, 3, Kit.Original, 3, rom, system));
        // Chosen shirts: RGB closer than 48 in every channel.
        Kit near = Kit.Original.With(KitRole.Shirt, KitColour.Rgb(0xE0 - 47, 0x20 + 47, 0x20));
        Kit far = Kit.Original.With(KitRole.Shirt, KitColour.Rgb(0xE0 - 48, 0x20, 0x20));
        Assert.True(KitClash.Clash(Red, 0, near, 2, rom, system));
        Assert.False(KitClash.Clash(Red, 0, far, 2, rom, system));
        Assert.True(KitClash.Clash(Red, 0, Red, 2, rom, system));
        // A chosen shirt against an original one: the original resolved through the palette tables.
        int nes = KitClash.PaletteColour(rom, 2, 2) * 3;
        Kit likeOriginal = Kit.Original.With(KitRole.Shirt, KitColour.Rgb(system[nes], system[nes + 1], system[nes + 2]));
        Assert.True(KitClash.Clash(likeOriginal, 0, Kit.Original, 2, rom, system));

        // Resolve: no clash keeps the choice; the guest's first non-clashing kit; else darkened.
        var chosen = new MatchKits(Red, Kit.Original, Red, Blue, "", "home");
        var apart = new MatchKits(Red, Kit.Original, far, Kit.Original);
        Assert.Same(apart, KitClash.Resolve(apart, 0, 2, Array.Empty<(string, Kit, Kit)>(), rom, system));
        var options = new (string, Kit, Kit)[] { ("home", Red, Blue), ("pink", near, Kit.Original), ("keeper-clash", Blue, Red), ("away", Blue, Blue) };
        MatchKits resolved = KitClash.Resolve(chosen, 0, 2, options, rom, system);
        Assert.Equal("away", resolved.Name(1));
        Assert.Equal(Blue, resolved.For(1, false));
        Assert.Equal(Blue, resolved.For(1, true));
        Assert.Equal(Red, resolved.For(0, false));
        MatchKits darkened = KitClash.Resolve(chosen, 0, 2, options.Take(2).ToArray(), rom, system);
        Assert.Equal("home", darkened.Name(1));
        Assert.Equal(KitColour.Rgb(0xE0 * 5 / 8, 0x20 * 5 / 8, 0x20 * 5 / 8), darkened.For(1, false)[KitRole.Shirt]);
        int black = 0x0F * 3;
        Assert.Equal(KitColour.Rgb((byte)(system[black] * 5 / 8), (byte)(system[black + 1] * 5 / 8), (byte)(system[black + 2] * 5 / 8)), darkened.For(1, false)[KitRole.Shorts]);
        Assert.True(darkened.For(1, false)[KitRole.ShirtShade].IsDefault);          // follows the light colour (5/8 of RGB)
        Assert.Equal(Blue, darkened.For(1, true));                                   // the keeper keeps the kit
        Assert.False(KitClash.Clash(Red, 0, darkened.For(1, false), 2, rom, system));
        // The same team on both sides with the original kits: the guest is darkened (white $30 at 5/8).
        MatchKits same3 = KitClash.Resolve(MatchKits.Original, 3, 3, new[] { ("", Kit.Original, Kit.Original) }, rom, system);
        int white = KitClash.PaletteColour(rom, 3, 2) * 3;
        Assert.Equal(KitColour.Rgb((byte)(system[white] * 5 / 8), (byte)(system[white + 1] * 5 / 8), (byte)(system[white + 2] * 5 / 8)), same3.For(1, false)[KitRole.Shirt]);
        Assert.True(same3.For(0, false).IsOriginal);
        Assert.False(KitClash.Clash(same3.For(0, false), 3, same3.For(1, true), 3, rom, system));
        Assert.False(KitClash.Clash(same3.For(0, true), 3, same3.For(1, false), 3, rom, system));
        // Deterministic.
        Assert.Equal(KitClash.Resolve(chosen, 0, 2, options, rom, system).ToBytes(), resolved.ToBytes());
    }

    /// <summary>With match kits set, each side wears its own kit whatever the teams (a team playing itself can be told apart); the
    /// per-team kits are not used.</summary>
    [SkippableFact]
    public void SideKitsColourEachSide()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var options = new ClassicMatchOptions(0, 11, 0x20, 1, 0x2525, new ClassicMatchEnvironment(0, 1, 0x50, 0, 1, 0, 0, 0));
        byte[] ram = ClassicMatch.NewMatch(rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray();
        byte[] system = SystemPalette();
        Kit a = Kit.Original.With(KitRole.Shirt, KitColour.Rgb(10, 20, 30));
        Kit b = Kit.Original.With(KitRole.Shirt, KitColour.Rgb(200, 100, 50));
        var palettes = new SpritePalettes(system) { Match = new MatchKits(a, Kit.Original, b, Kit.Original) };
        palettes.SetKit(SpritePalettes.TeamOf(ram, 0), false, Kit.Original.With(KitRole.Shirt, KitColour.Rgb(9, 9, 9)));   // ignored
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer { Palettes = palettes } };
        p.StepState.ViewRule = ClassicViewRule.Wide;
        p.InterruptsFromState(ram);
        int side0 = SpritePalettes.ChrIndex(0, 2), side1 = SpritePalettes.ChrIndex(1, 2);
        var canvas = new byte[ModernView.WideWidth * ModernView.WideHeight];
        long pixels0 = 0, pixels1 = 0;
        int frames = 0;
        var random = new Random(5);
        byte[] pads = new byte[4];
        for (int step = 0; step < 600; step++)
        {
            if (random.Next(4) == 0) pads[0] = (byte)(random.Next(256) & 0xDF);
            p.Step(ram, rom, pads, frame =>
            {
                if (!p.FieldViewRendered) return;
                ModernView.Compose(p, frame, canvas);
                frames++;
                foreach (byte c in canvas) { if (c == side0) pixels0++; else if (c == side1) pixels1++; }
                Assert.True(palettes.Colours.Slice((side0 - SpritePalettes.FirstColour) * 3, 3).SequenceEqual(new byte[] { 10, 20, 30 }));
                Assert.True(palettes.Colours.Slice((side1 - SpritePalettes.FirstColour) * 3, 3).SequenceEqual(new byte[] { 200, 100, 50 }));
            });
        }
        output.WriteLine($"{frames} field frames: side 0 shirt {pixels0} px, side 1 shirt {pixels1} px");
        Assert.True(frames > 500);
        Assert.True(pixels0 > 0 && pixels1 > 0);
    }
}
