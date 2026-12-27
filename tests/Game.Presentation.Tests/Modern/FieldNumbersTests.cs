using System;
using System.Linq;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Presentation.Tests.Modern;

/// <summary>E25.k: the humans' numbers over their players in the field view.</summary>
public sealed class FieldNumbersTests
{
    private const int W = 128, H = 96;

    private static byte[] Ram(int obj, int x, int y, int z)
    {
        var ram = new byte[0x800];
        ram[0x314 + obj] = (byte)x; ram[0x327 + obj] = (byte)(x >> 8);
        ram[0x34D + obj] = (byte)y; ram[0x360 + obj] = (byte)(y >> 8);
        ram[0x386 + obj] = (byte)z; ram[0x399 + obj] = (byte)(z >> 8);
        return ram;
    }

    // The digit (scaled) at (x, y), -1 when none matches.
    private static int Digit(byte[] view, int x, int y, int scale = FieldNumbers.Scale)
    {
        var rows = new byte[Hud.TinyHeight];
        for (int r = 0; r < Hud.TinyHeight; r++)
            for (int c = 0; c < Hud.TinyWidth; c++)
                if (view[(y + r * scale) * W + x + c * scale] == Hud.Text) rows[r] |= (byte)(1 << (Hud.TinyWidth - 1 - c));
        return Array.FindIndex(Hud.TinyDigits, d => d.SequenceEqual(rows));
    }

    [Theory]
    [InlineData(0, 3, 11)]
    [InlineData(1, 4, 12)]
    public void BothPadLayoutsShowTheKeeperPositionExceptInCareer(int team, int keeper, int lastField)
    {
        var humans = new HumanControl();
        byte human = (byte)(team + 1);
        var config = new MatchConfig(2, 1, hostTeam: team);
        foreach (HumanControl? controls in new HumanControl?[] { null, humans })
        {
            byte[] ram = Ram(10, 40, 80, 0);
            ram[0x56A] = 10;
            humans.SetObject(human, 10);
            byte[] Draw(MatchRules? rules)
            {
                var view = new byte[W * H];
                FieldNumbers.Draw(ram, controls, view, W, H, 0, 0, [0, 0, human, 0], compact: rules?.Netplay == true, rules: rules);
                return view;
            }
            Assert.Equal(human, Digit(Draw(null), 37, 36));
            Assert.Equal(human, Digit(Draw(MatchRules.ForNetplay(config, japanCareer: true)), 39, 41, 1));
            Assert.Equal(keeper, Digit(Draw(new MatchRules(config)), 37, 36));
            Assert.Equal(keeper, Digit(Draw(MatchRules.ForNetplay(config)), 39, 41, 1));

            // After a switch the same pad controls the last outfield player, a two-digit number.
            ram = Ram(8, 40, 80, 0);
            ram[0x56A] = 8;
            humans.SetObject(human, 8);
            byte[] local = Draw(new MatchRules(config)), online = Draw(MatchRules.ForNetplay(config));
            Assert.Equal(1, Digit(local, 33, 36));
            Assert.Equal(lastField % 10, Digit(local, 41, 36));
            Assert.Equal(1, Digit(online, 37, 33, 1));
            Assert.Equal(lastField % 10, Digit(online, 41, 33, 1));
        }
    }

    [Fact]
    public void EachHumanGetsItsNumberWhereTheMarkerFloats()
    {
        var humans = new HumanControl();
        humans.SetObject(7, 3);
        humans.SetObject(12, 4);
        byte[] ram = Ram(3, 40, 80, 0);
        ram[0x314 + 4] = 90; ram[0x34D + 4] = 90; ram[0x386 + 4] = 8;
        var view = new byte[W * H];
        FieldNumbers.Draw(ram, humans, view, W, H, 0, 0);
        // object 3: lifted 80, the marker's last line 80 − $20 − 11 + 8 = 45; the digit 10 lines tall from 36, 6 wide centred on x 40.
        Assert.Equal(7, Digit(view, 37, 36));
        Assert.Equal(Hud.Backdrop, view[35 * W + 37]);                          // the outline above
        // object 4: "12" (14 px) centred on x 90, lifted 90 − 8 = 82: rows 38-47.
        Assert.Equal(1, Digit(view, 83, 38));
        Assert.Equal(2, Digit(view, 91, 38));
    }

    [Fact]
    public void OnlineNumbersUseFiveRowsAndTheMinimapMapping()
    {
        var ram = Ram(3, 40, 80, 0);
        ram[0x568] = 3;
        var view = new byte[W * H];
        FieldNumbers.Draw(ram, null, view, W, H, 0, 0, new byte[] { 2, 0, 0, 0 }, compact: true);
        Assert.Equal(2, Digit(view, 39, 33, 1));
        Assert.Equal(Hud.Backdrop, view[32 * W + 39]);
        var humans = new HumanControl();
        humans.SetObject(12, 3);
        Array.Clear(view);
        FieldNumbers.Draw(ram, humans, view, W, H, 0, 0, compact: true);
        Assert.Equal(1, Digit(view, 37, 33, 1));
        Assert.Equal(2, Digit(view, 41, 33, 1));
        Assert.DoesNotContain(Hud.Text, view.Take(33 * W));
    }

    [Fact]
    public void KeeperRemainsAtTheMarkerAndClusteredLabelsStackWithoutErasingEachOther()
    {
        var humans = new HumanControl();
        byte[] ram = Ram(10, 40, 72, 0);
        humans.SetObject(1, 10);
        for (byte o = 0; o < 3; o++)
        {
            humans.SetObject(10 + o, o);
            ram[0x314 + o] = 40;
            ram[0x34D + o] = 80;
        }
        var view = new byte[W * H];
        FieldNumbers.Draw(ram, humans, view, W, H, 0, 0, compact: true);
        Assert.Equal(1, Digit(view, 39, 33, 1));
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(1, Digit(view, 37, 25 - i * 8, 1));
            Assert.Equal(i, Digit(view, 41, 25 - i * 8, 1));
        }
    }

    [Fact]
    public void WhenNoRoomRemainsTheLabelNeverCutsIntoTheHeadOrLeavesAnOutline()
    {
        var humans = new HumanControl();
        humans.SetObject(8, 0);
        var ram = Ram(0, 40, 48, 4);
        var view = new byte[W * H];
        FieldNumbers.Draw(ram, humans, view, W, H, 0, 0, compact: true);
        Assert.Equal(8, Digit(view, 39, 1, 1));
        Array.Clear(view);
        FieldNumbers.Draw(ram, humans, view, W, H, 0, 0, compact: true,
            parts: new[] { new SpritePart(39, 5, 0, 0, 0) });
        Assert.All(view, x => Assert.Equal(0, x));
    }

    [Theory]
    [InlineData(256, 0, 0, 0)]
    [InlineData(416, 80, 0, 8)]
    [InlineData(640, 192, 32, 24)]
    public void LabelsClearActualPartBoundsWithScrollJumpAndAnAdjacentAi(int width, int dx, int dy, int z)
    {
        byte[] ram = Ram(3, 184, 145 + z, z);
        ram[0xF0] = 144;
        ram[0xF2] = 70;
        ram[0xF5] = 5;
        ram[0x568] = 3;
        // The tall head includes the former last line of the label. An adjacent AI also occupies its new position.
        SpritePart[] parts = [SpritePart.T358(38, 42, 0, 0, 3), new SpritePart(30, 29, 1, 0, 2)];
        for (int number = 1; number <= 12; number++)
        {
            var humans = new HumanControl();
            humans.SetObject(number, 3);
            var view = new byte[width * 160];
            var fourPads = new byte[view.Length];
            foreach (var p in parts)
                for (int y = 1; y <= 8; y++)
                    view.AsSpan((p.Y + y + dy) * width + p.X + dx, 8).Fill(80);
            view.CopyTo(fourPads, 0);
            var before = view.ToArray();
            FieldNumbers.Draw(ram, humans, view, width, 160, dx, dy, compact: true, parts: parts);
            FieldNumbers.Draw(ram, null, fourPads, width, 160, dx, dy, new byte[] { (byte)number }, true, parts);
            Assert.Equal(view, fourPads);
            Assert.Contains(Hud.Text, view);
            for (int pixel = 0; pixel < view.Length; pixel++)
                if (before[pixel] != 0) Assert.Equal(before[pixel], view[pixel]);
        }
    }

    [SkippableFact]
    public void ActualPlayerFramesKeepAllPixelsThroughBothFacingsAndVerticalLift()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        Skip.IfNot(File.Exists(path), "Private T358 ROM not available.");
        var image = T358SpriteImage.Parse(T358Sprites.PackFile(File.ReadAllBytes(path)));
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var players = new T358Players(image, new byte[192]);
        var ppu = new PpuState(LocalAssets.Rom.Chr) { Mask = 0x18 };
        var parts = new List<SpritePart>();
        var humans = new HumanControl();
        humans.SetObject(12, 0);
        byte[] ram = MatchStarter.Start(new MatchConfig(1, 0), rom, 0x1234).Ram.ToArray();
        ram[0x58] = ram[0x59] = ram[0x74] = 0;
        Array.Clear(ram, 0xF0, 6);
        ram[0x314] = 64;
        ram[0x327] = ram[0x360] = ram[0x399] = 0;
        var view = new byte[W * H];
        var background = new bool[W * H];
        int frames = 0;
        foreach (byte facing in new byte[] { 0, 128 })
            for (int index = 0; index < 128; index++)
            {
                ram[0x4A3] = facing;
                ram[0x459] = (byte)index;
                ram[0x46C] = 0;
                ram[0x34D] = 90;
                ram[0x386] = (byte)(index % 16);
                players.Update(ram, rom, ppu);
                parts.Clear();
                players.Emit(ram, 0, 64, 90 - ram[0x386], 0xFF, 0, parts, true);
                if (parts.Count == 0) continue;
                // Repeat a high pose four pixels to the right in the same column.
                // The old marker overwrote 21 of the second figure's pixels.
                if (facing == 0 && index == 15) players.Emit(ram, 0, 68, 61 - ram[0x386], 0xFF, 0, parts, true);
                Array.Clear(view);
                SpriteLayer.Render(ppu, parts, 0, W, H, view, background, false, players);
                var before = view.ToArray();
                FieldNumbers.Draw(ram, humans, view, W, H, 0, 0, compact: true, parts: parts);
                Assert.Contains(Hud.Text, view);
                for (int pixel = 0; pixel < view.Length; pixel++)
                    if (before[pixel] != 0) Assert.Equal(before[pixel], view[pixel]);
                frames++;
            }
        Assert.True(frames >= 100);
    }

    [Fact]
    public void HiddenObjectsAndBotsGetNone()
    {
        var humans = new HumanControl();
        humans.SetObject(1, 0);
        byte[] ram = Ram(0, 40, 80, 0);
        ram[0x74] = 0x7F;
        var view = new byte[W * H];
        FieldNumbers.Draw(ram, humans, view, W, H, 0, 0);
        Assert.All(view, b => Assert.Equal(0, b));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OtherPlayersCannotMoveALocalLabel(bool replacement)
    {
        var ram = Ram(3, 40, 80, 0);
        ram[0x568] = 3;
        var rules = new MatchRules(new MatchConfig(1, 0));
        SpritePart Part(int owner) => replacement ? SpritePart.T358(38, 31, 0, 0, (byte)owner)
            : new SpritePart(38, 31, 1, 0, owner);
        byte[] Draw(params SpritePart[] parts)
        {
            var pixels = new byte[W * H];
            FieldNumbers.Draw(ram, null, pixels, W, H, 0, 0, [1], compact: true, parts: parts, rules: rules);
            return pixels;
        }

        var alone = Draw();
        Assert.Contains(Hud.Text, alone);
        Assert.Equal(alone, Draw(Part(2)));
        Assert.NotEqual(alone, Draw(Part(3)));
    }
}
