using Kunio.Game.Content.Packs;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Core.Sprites;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Content.Tests.Teams;

/// <summary>E27.b: the compact art template (v2) and the old one (v1), research/notes/SPRITE_TEMPLATE.md.</summary>
public sealed class TeamArtSheetTests
{
    private static readonly Lazy<T358SpriteImage?> SharedImage = new(() =>
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        return File.Exists(path) ? T358SpriteImage.Parse(T358Sprites.PackFile(File.ReadAllBytes(path))) : null;
    });

    private static T358SpriteImage Image()
    {
        Skip.If(SharedImage.Value is null, "Private T358 ROM not available.");
        return SharedImage.Value!;
    }

    [SkippableFact]
    public void BodyBaseRetainsOriginalDepthAndTemplateImportPreservesPaint()
    {
        var image = Image();
        var art = TeamArt.FromImage(image, 0);
        foreach (bool keeper in new[] { false, true })
            foreach (int m in TeamArtSheet.EditorFrames(image))
            {
                var before = TeamArtSheet.Layout(image, art, 0, 0, m, keeper);
                var drawing = art.EditDrawing(0, m, keeper);
                drawing.Base = before.Body;
                var after = TeamArtSheet.Layout(image, art, 0, 0, m, keeper);
                Assert.Equal(before.Index, after.Index);
                drawing.Base = null;
            }
        var custom = art.EditDrawing(0, 0, false);
        custom.Base = new byte[PixelLayers.FrameSize];
        custom.Base[8] = 3;
        custom.Layers.Add(new PixelLayer("帽子", new byte[PixelLayers.FrameSize]));
        custom.Layers[0].Pixels[9] = 15;
        var cell = TeamArtSheet.Layout(image, art, 0, 0, 0);
        Assert.Equal(3, cell.Index[8] & 15);
        Assert.Equal(15, cell.Index[9] & 15);
        var png = TeamArtSheet.Export(image, art, 0);
        var imported = TeamArtSheet.Import(image, art, 0, png, new List<ArtProblem>());
        Assert.Equal(art.ToBytes(), imported!.ToBytes());
    }

    [SkippableFact]
    public void HeadGroupsCoverEveryFrameOnce()
    {
        T358SpriteImage image = Image();
        IReadOnlyList<HeadGroup> groups = TeamArtSheet.HeadGroups(image);
        IReadOnlyList<int> frames = TeamArtSheet.Frames(image);
        Assert.Equal(136, frames.Count);
        Assert.Equal(26, groups.Count);                                          // 36 compositions, mirrors folded (E27 survey)
        Assert.Equal(frames, groups.SelectMany(g => g.Frames).OrderBy(m => m));
        Assert.All(groups.Where(g => !g.Frames.Contains(0x26)), g => Assert.Equal(g.Frame, g.Frames[0]));
    }

    // E27.o: the developer saw the template's shared cell "26" as a head alone. Group {$26, $27} draws $27 (the same head pieces at the
    // same offsets, with a body), so its shared cell shows body pixels and its head cells are labelled $27.
    [SkippableFact]
    public void TemplateDrawsTheGroupOfTheBodylessFrameWithABody()
    {
        T358SpriteImage image = Image();
        HeadGroup group = Assert.Single(TeamArtSheet.HeadGroups(image), g => g.Frames.Contains(0x26));
        Assert.Equal(new[] { 0x26, 0x27 }, group.Frames);
        Assert.Equal(0x27, group.Frame);
        var pieces26 = new List<T358Piece>();
        var pieces27 = new List<T358Piece>();
        image.PlayerFrame(0x26, pieces26);
        image.PlayerFrame(0x27, pieces27);
        Assert.Equal(pieces26.Where(p => p.Tile < 0x80), pieces27.Where(p => p.Tile < 0x80));
        TeamArt art = TeamArt.FromImage(image, 0);
        Assert.Contains(TeamArtSheet.Layout(image, art, 0, 0, group.Frame).Index, v => v >= TeamArtSheet.BodyIndex);
    }

    // E27.k: the developer saw frame $26 as a head alone. Its body tiles are blank in every classic team (outfield and goalkeeper), so
    // the editor does not list it; its head is edited through $27 (same head group). Every listed frame draws a body.
    [SkippableFact]
    public void EditorFramesLeaveOutTheBodylessFrame()
    {
        T358SpriteImage image = Image();
        IReadOnlyList<int> frames = TeamArtSheet.EditorFrames(image);
        Assert.Equal(TeamArtSheet.Frames(image).Where(m => m != 0x26), frames);
        Assert.Contains(TeamArtSheet.HeadGroups(image), g => g.Frames.Contains(0x26) && g.Frames.Contains(0x27));
        TeamArt art = TeamArt.FromImage(image, 0);
        Assert.All(frames, m => Assert.Contains(TeamArtSheet.Layout(image, art, 0, 0, m).Index, v => v >= TeamArtSheet.BodyIndex));
    }

    [SkippableFact]
    public void CompactTemplateIsMuchSmaller()
    {
        TemplateLayout g = TeamArtSheet.Geometry(Image());
        Assert.True(g.Width * g.Height * 4 <= TeamArtSheet.Width * TeamArtSheet.Height, $"v2 is {g.Width} x {g.Height}");
    }

    [SkippableFact]
    public void EveryClassicTeamRoundTrips()
    {
        T358SpriteImage image = Image();
        var problems = new List<ArtProblem>();
        for (int team = 0; team < T358SpriteImage.Teams; team++)
        {
            TeamArt art = TeamArt.FromImage(image, team);
            TeamArt? same = TeamArtSheet.Import(image, art, team, TeamArtSheet.Export(image, art, team), problems);
            Assert.True(same != null, string.Join("; ", problems));
            Assert.Equal(art.ToBytes(), same!.ToBytes());
        }
    }

    // A template read over a baseline carries every head pixel it draws: exporting the result gives the same template. v2 over another
    // team's art (heads only: no body decides which piece owns a pixel); v1 only over the art it was exported from (its ownership
    // depends on the baseline's opaque head pixels beside the bodies, SPRITE_TEMPLATE.md "Import rules").
    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TemplateCarriesEveryDrawnHeadPixel(bool v1)
    {
        T358SpriteImage image = Image();
        Func<TeamArt, int, byte[]> export = v1 ? (a, t) => TeamArtSheet.ExportV1(image, a, t) : (a, t) => TeamArtSheet.Export(image, a, t);
        var problems = new List<ArtProblem>();
        foreach ((int from, int over) in new[] { (5, 0), (0, 11), (13, 3) })
        {
            TeamArt source = TeamArt.FromImage(image, from);
            byte[] png = export(source, from);
            TeamArt? read = TeamArtSheet.Import(image, TeamArt.FromImage(image, v1 ? from : over), from, png, problems);
            Assert.True(read != null, string.Join("; ", problems.Take(5)));
            Assert.Equal(IndexedPng.Decode(png, 8192).Pixels, IndexedPng.Decode(export(read!, from), 8192).Pixels);
        }
    }

    [SkippableFact]
    public void OneChangedHeadPixelChangesTheTile()
    {
        T358SpriteImage image = Image();
        TemplateLayout g = TeamArtSheet.Geometry(image);
        TeamArt art = TeamArt.FromImage(image, 5);
        IndexedPng sheet = IndexedPng.Decode(TeamArtSheet.Export(image, art, 5), 8192);
        const int character = 2;
        ArtCell cell = TeamArtSheet.Layout(image, art, 5, character, g.Groups[3].Frame, bodies: false);
        (int left, int top) = g.HeadCell(character, 3);
        RectI box = g.Groups[3].Box;
        int k = Enumerable.Range(0, cell.Head.Length).First(i => cell.Head[i] >= 0 && cell.Index[i] != 0);
        int x = k % TeamArtSheet.CellWidth, y = k / TeamArtSheet.CellWidth, head = cell.Head[k];
        int slot = art.HeadPixel(character, head >> 6, head >> 3 & 7, head & 7) == 9 ? 10 : 9;
        byte[] pixels = sheet.Pixels.ToArray();
        pixels[(top + 1 + y - box.Y) * g.Width + left + 1 + x - box.X] = (byte)(16 * character + slot);
        var problems = new List<ArtProblem>();
        TeamArt? read = TeamArtSheet.Import(image, art, 5, IndexedPng.Encode(g.Width, g.Height, pixels, sheet.Palette), problems);
        Assert.True(read != null, string.Join("; ", problems));
        Assert.Equal(slot, read!.HeadPixel(character, head >> 6, head >> 3 & 7, head & 7));
        var tiles = new HashSet<(int, int)>();                                  // only that pixel's tile changed (4 planes, 32 bytes a tile)
        for (int c = 0; c < TeamArt.Characters; c++)
            for (int i = 0; i < art.Heads[c].Length; i++)
                if (art.Heads[c][i] != read.Heads[c][i]) tiles.Add((c, i / 32));
        Assert.Equal((character, head >> 6 >> 5), Assert.Single(tiles));
    }

    [SkippableFact]
    public void WrongSizeIsRefused()
    {
        T358SpriteImage image = Image();
        TeamArt art = TeamArt.FromImage(image, 0);
        var problems = new List<ArtProblem>();
        Assert.Null(TeamArtSheet.Import(image, art, 0, IndexedPng.Encode(8, 8, new byte[64], new byte[768]), problems));
        Assert.Equal(ArtProblemKind.BadImage, Assert.Single(problems).Kind);
    }
}
