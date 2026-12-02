using Kunio.Nes.Oracle;
using Kunio.Nes.Oracle.T358;
using Xunit;

namespace Kunio.Nes.Oracle.Tests;

/// <summary>
/// E12.f: the static sprite model (<see cref="T358SpriteData"/>) against the running hack (<see cref="T358Machine"/>): the tiles
/// the uploader copied to PPU $A000+ for every object on screen, and the colours of every player palette row and of the ball's effect
/// colours. Private ROM; skipped when absent.
/// </summary>
public sealed class T358SpriteTests
{
    [SkippableTheory]
    [InlineData(-1, -1)]   // default teams: Japan 1 against Italy
    [InlineData(7, 1)]     // Mexico against Japan 2 (ids written on 02/86)
    public void StaticFramesAndColoursMatchTheMachine(int team0, int team1)
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Private T358 ROM not available.");
        byte[] rom = File.ReadAllBytes(path);
        var m = new T358Machine(rom) { LatchedOuter = true };
        var d = new T358SpriteData(rom);
        long start = T358Menus.ToMatch(m, team0, team1);
        while (m.Frames < start + 300) m.RunFrame();                         // past the fade-in of the kickoff screen

        int tiles = 0, colours = 0;
        for (int obj = 0; obj <= 12; obj++)
        {
            int type = m.Wram[0x1B50 + obj], frame = m.Wram[0x1B60 + obj];
            Assert.True(type <= 1, $"object {obj}: type {type} (kickoff has players and the ball only)");
            IReadOnlyList<T358Piece> record = (type == 0 ? d.PlayerFrame(frame) : d.BallFrame(frame))!;
            Assert.NotNull(record);
            int side = obj & 1, team = m.Ram[0x52C + side], character = m.Ram[0x532 + obj];
            bool uploaded = m.Wram[0x1A40 + obj] != 0;                        // $7A40: on screen; the uploader skips the others ($9048)
            foreach (T358Piece p in record.Where(_ => uploaded))
            {
                int chr = type == 0 ? d.PlayerTileOffset(team, character, frame, p.Tile, keeper: obj >= 10) : d.BallTileOffset(frame, p.Tile, false);
                int address = d.UploadAddress(obj, p.Slot);
                Assert.True(d.Tile(chr).SequenceEqual(m.ExtraPpu.AsSpan(address, 32)), $"object {obj} frame {frame:X2} slot {p.Slot}: tile ${p.Tile:X2} at ${address:X4} team {team} character {character}: expected {Convert.ToHexString(d.Tile(chr))} got {Convert.ToHexString(m.ExtraPpu.AsSpan(address, 32))}");
                tiles++;
            }
            if (type != 0) continue;
            int kit = m.Ram[(obj >= 10 ? 0x7AE : 0x7AC) + side];
            byte[] expected = d.ShirtColours(kit).Concat(d.ShortsColours(kit)).Concat(d.CharacterColours(team, character)).ToArray();
            for (int slot = 3; slot <= 11; slot++)
            {
                int value = m.Palette[0x40 + obj * 16 + slot];
                Assert.True(expected.AsSpan((slot - 3) * 3, 3).SequenceEqual(m.Colours.AsSpan(value * 3, 3)), $"object {obj} slot {slot} (colour ${value:X2})");
                colours++;
            }
        }
        byte[] effect = d.BallEffectColours(m.Wram[0x1B6C]);
        Assert.True(effect.AsSpan().SequenceEqual(m.Colours.AsSpan(0x1F * 3, 12)), "ball effect colours $1F-$22");
        foreach ((int index, byte[] rgb) in d.SharedColours().Where(c => c.Key is 0x31 or 0x32 || c.Key is >= 0x23 and <= 0x2F))
            Assert.True(rgb.AsSpan().SequenceEqual(m.Colours.AsSpan(index * 3, 3)), $"stage colour ${index:X2}");
        Assert.True(tiles > 80 && colours == 12 * 9, $"{tiles} tiles, {colours} colours compared");
    }
}
