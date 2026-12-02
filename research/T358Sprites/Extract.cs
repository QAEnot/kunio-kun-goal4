using System.Text.Json;
using Kunio.Nes.Oracle.T358;

namespace Kunio.Research.T358Sprites;

/// <summary>
/// E12.f: writes one sheet per team (every player frame of its six characters and the goalkeeper body) and one sheet per super
/// shot (the ball frames of the super and of its chain), with JSON descriptions. Output is ROM-derived: artifacts/ only.
/// </summary>
public static class Extract
{
    // Team names by T358 id (developer, 2026-12-02; T358-LINEUP.md).
    public static readonly string[] TeamSlugs =
    {
        "japan1", "japan2", "italy", "germany", "argentina", "brazil", "cameroon", "mexico", "mongolia", "thailand", "england",
        "guinea", "senegal", "korea",
    };

    private const int Gap = 1, Label = 7;

    public static void Run(byte[] rom, string outDir, string? namesPath)
    {
        var d = new T358SpriteData(rom);
        Dictionary<string, string> names = LoadNames(namesPath);
        var shared = d.SharedColours();
        Directory.CreateDirectory(Path.Combine(outDir, "teams"));
        Directory.CreateDirectory(Path.Combine(outDir, "supers"));

        int[] playerFrames = Enumerable.Range(0, 256).Where(m => d.PlayerFrame(m) is { Count: > 0 }).ToArray();
        (int x0, int y0, int x1, int y1) box = Bounds(playerFrames.Select(m => d.PlayerFrame(m)!));
        Console.WriteLine($"player frames: {playerFrames.Length}, box x {box.x0}..{box.x1} y {box.y0}..{box.y1}");

        for (int team = 0; team < T358SpriteData.Teams; team++)
            TeamSheet(d, shared, names, team, playerFrames, box, outDir);
        Kits(d, outDir);
        Supers(d, shared, names, outDir);
    }

    private static Dictionary<string, string> LoadNames(string? path)
    {
        if (path == null || !File.Exists(path)) return new();
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement s = doc.RootElement.TryGetProperty("strings", out JsonElement inner) ? inner : doc.RootElement;
        return s.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.String).ToDictionary(p => p.Name, p => p.Value.GetString()!);
    }

    private static string PlayerName(Dictionary<string, string> names, int team, int character) =>
        names.TryGetValue($"player.{team}.{character}", out string? n) ? n : $"p{character}";

    private static (int, int, int, int) Bounds(IEnumerable<IReadOnlyList<T358Piece>> frames)
    {
        int x0 = 0, y0 = 0, x1 = 0, y1 = 0;
        foreach (T358Piece p in frames.SelectMany(f => f))
        {
            x0 = Math.Min(x0, p.Dx); y0 = Math.Min(y0, p.Dy); x1 = Math.Max(x1, p.Dx + 8); y1 = Math.Max(y1, p.Dy + 8);
        }
        return (x0, y0, x1, y1);
    }

    // Palette row of object o (0-11): slot 0 transparent, 1-2 stage colours $31/$32, 3-4 shirt, 5-6 shorts, 7-11 character,
    // 12-15 the group colours of o % 4 ($1F-$22, $23-$26, $27-$2A, $2B $2C $2E $2F; palette RAM rows $40-$F0).
    private static readonly int[][] Groups = { new[] { 0x1F, 0x20, 0x21, 0x22 }, new[] { 0x23, 0x24, 0x25, 0x26 }, new[] { 0x27, 0x28, 0x29, 0x2A }, new[] { 0x2B, 0x2C, 0x2E, 0x2F } };

    private static byte[][] PlayerRow(T358SpriteData d, IReadOnlyDictionary<int, byte[]> shared, int team, int character, int obj, int kit, byte[] effect)
    {
        var row = new byte[16][];
        row[0] = new byte[3];
        row[1] = shared[0x31]; row[2] = shared[0x32];
        byte[] shirt = d.ShirtColours(kit), shorts = d.ShortsColours(kit), ch = d.CharacterColours(team, character);
        row[3] = shirt[..3]; row[4] = shirt[3..6]; row[5] = shorts[..3]; row[6] = shorts[3..6];
        for (int i = 0; i < 5; i++) row[7 + i] = ch[(i * 3)..(i * 3 + 3)];
        for (int i = 0; i < 4; i++) row[12 + i] = Group(shared, effect, Groups[obj % 4][i]);
        return row;
    }

    private static byte[] Group(IReadOnlyDictionary<int, byte[]> shared, byte[] effect, int index) =>
        index is >= 0x1F and <= 0x22 ? effect[((index - 0x1F) * 3)..((index - 0x1F) * 3 + 3)] : shared.TryGetValue(index, out byte[]? c) ? c : new byte[3];

    private sealed class Canvas
    {
        public readonly int W, H;
        public readonly byte[] Rgba, Slots;
        public Canvas(int w, int h) { W = w; H = h; Rgba = new byte[w * h * 4]; Slots = new byte[w * h * 2]; }

        public void Put(int x, int y, byte[] rgb, int slot, bool fixedRow)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            int i = (y * W + x) * 4;
            Rgba[i] = rgb[0]; Rgba[i + 1] = rgb[1]; Rgba[i + 2] = rgb[2]; Rgba[i + 3] = 255;
            Slots[(y * W + x) * 2] = (byte)(slot * 16 + (fixedRow ? 8 : 0)); Slots[(y * W + x) * 2 + 1] = 255;
        }

        public void Text(int x, int y, string s, byte grey = 150)
        {
            foreach (char ch in s)
            {
                string[] g = TinyFont.Glyph(ch);
                for (int r = 0; r < 5; r++)
                    for (int c = 0; c < 3; c++)
                        if (g[r][c] == '#' && x + c < W && y + r < H)
                        {
                            int i = ((y + r) * W + x + c) * 4;
                            Rgba[i] = Rgba[i + 1] = Rgba[i + 2] = grey; Rgba[i + 3] = 255;
                        }
                x += 4;
            }
        }
    }

    /// <summary>Paints a record at (ox, oy) = object position; later pieces cover earlier ones (the OAM builder reverses them).</summary>
    private static void Paint(Canvas c, T358SpriteData d, IReadOnlyList<T358Piece> frame, int ox, int oy, Func<T358Piece, int> chrOffset, Func<int, byte[][]> rowOf)
    {
        foreach (T358Piece p in frame)
        {
            int off = chrOffset(p);
            int fixedRow = p.Attr & 0x0F;
            byte[][] row = rowOf(fixedRow);
            for (int r = 0; r < 8; r++)
                for (int k = 0; k < 8; k++)
                {
                    int slot = d.Pixel(off, (p.Attr & 0x80) != 0 ? 7 - r : r, (p.Attr & 0x40) != 0 ? 7 - k : k);
                    if (slot != 0) c.Put(ox + p.Dx + k, oy + p.Dy + r, row[slot], slot, fixedRow != 0);
                }
        }
    }

    private static void TeamSheet(T358SpriteData d, IReadOnlyDictionary<int, byte[]> shared, Dictionary<string, string> names, int team,
        int[] frames, (int x0, int y0, int x1, int y1) box, string outDir)
    {
        const int columns = 16;
        int cw = box.x1 - box.x0, ch = box.y1 - box.y0, cellW = cw + Gap, cellH = ch + Label + Gap;
        int rowsPerBlock = (frames.Length + columns - 1) / columns, blockH = 9 + rowsPerBlock * cellH;
        // Blocks: six characters (outfield bodies), then the goalkeeper bodies of character 5 (the slot-5 keeper by default).
        var blocks = Enumerable.Range(0, 6).Select(c => (character: c, keeper: false)).Append((character: 5, keeper: true)).ToArray();
        var canvas = new Canvas(columns * cellW, blocks.Length * blockH);
        var json = new List<object>();
        byte[] effect = d.BallEffectColours(0);                                // $1F-$22 follow the ball frame; frame 0 = rolling ball
        for (int b = 0; b < blocks.Length; b++)
        {
            (int character, bool keeper) = blocks[b];
            int obj = keeper ? 10 : character * 2;                            // side 0: object = 2 x slot; the keeper is object 10
            int top = b * blockH;
            canvas.Text(1, top + 2, $"{TeamSlugs[team].ToUpperInvariant()} {character} {(keeper ? "GK" : "")}".TrimEnd(), 220);
            var cells = new List<object>();
            for (int i = 0; i < frames.Length; i++)
            {
                int m = frames[i];
                IReadOnlyList<T358Piece> f = d.PlayerFrame(m)!;
                int cx = (i % columns) * cellW, cy = top + 9 + (i / columns) * cellH;
                canvas.Text(cx + 1, cy, m.ToString("X2"));
                int ox = cx - box.x0, oy = cy + Label - box.y0;
                Paint(canvas, d, f, ox, oy, p => d.PlayerTileOffset(team, character, m, p.Tile, keeper),
                    n => PlayerRow(d, shared, team, character, n == 0 ? obj : n, 0x00, effect));
                cells.Add(new { frame = m, x = cx, y = cy + Label, w = cw, h = ch, anchorX = ox, anchorY = oy });
            }
            json.Add(new
            {
                character, keeper, name = PlayerName(names, team, character), objectRow = obj,
                super = d.SuperOf(team, character), superPower = d.SuperPower(team, character),
                palette = PlayerRow(d, shared, team, character, obj, 0x00, effect).Select(Hex).ToArray(),
                cells,
            });
        }
        string baseName = Path.Combine(outDir, "teams", $"{team:D2}_{TeamSlugs[team]}");
        Png.SaveRgba(canvas.Rgba, canvas.W, canvas.H, baseName + ".png");
        Png.SaveGreyAlpha(canvas.Slots, canvas.W, canvas.H, baseName + ".slots.png");
        File.WriteAllText(baseName + ".json", JsonSerializer.Serialize(new
        {
            team, slug = TeamSlugs[team], kit = "home: shirt 0, shorts 0 (side 0 default $07AC = $00)", cellWidth = cw, cellHeight = ch,
            note = "anchor = object position; slots.png grey = slot x 16 (+8 for fixed-row pixels)", blocks = json,
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{baseName}.png {canvas.W}x{canvas.H}");
    }

    private static string Hex(byte[] rgb) => Convert.ToHexString(rgb);

    private static void Kits(T358SpriteData d, string outDir)
    {
        var canvas = new Canvas(16 * 20 + 30, 2 * 16 + 4);
        var kits = new List<object>();
        for (int k = 0; k < 16; k++)
        {
            byte[] shirt = d.ShirtColours(k), shorts = d.ShortsColours(k << 4);
            for (int part = 0; part < 2; part++)
            {
                byte[] c = part == 0 ? shirt : shorts;
                for (int y = 0; y < 14; y++)
                    for (int x = 0; x < 18; x++)
                        canvas.Put(30 + k * 20 + x, part * 16 + 2 + y, x < 9 ? c[..3] : c[3..6], 0, false);
            }
            kits.Add(new { kit = k, shirt = new[] { Hex(shirt[..3]), Hex(shirt[3..]) }, shorts = new[] { Hex(shorts[..3]), Hex(shorts[3..]) } });
        }
        canvas.Text(1, 6, "SHIRT", 220); canvas.Text(1, 22, "SHORT", 220);
        Png.SaveRgba(canvas.Rgba, canvas.W, canvas.H, Path.Combine(outDir, "kits.png"));
        File.WriteAllText(Path.Combine(outDir, "kits.json"), JsonSerializer.Serialize(new
        {
            note = "kit byte $07AC/$07AD (keepers $07AE/$07AF): low nibble = shirt (slots 3, 4), high nibble = shorts (slots 5, 6). Defaults: side 0 $00, side 1 $3A.",
            kits,
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void Supers(T358SpriteData d, IReadOnlyDictionary<int, byte[]> shared, Dictionary<string, string> names, string outDir)
    {
        var owners = new SortedDictionary<int, List<(int team, int character)>>();
        for (int t = 0; t < T358SpriteData.Teams; t++)
            for (int c = 0; c < 6; c++)
            {
                int s = d.SuperOf(t, c);
                if (!owners.TryGetValue(s, out var list)) owners[s] = list = new();
                list.Add((t, c));
            }
        // $01 and $02: the zone / height supers of every player (08/09 $BB16 table: values 01, 02; 01 and 02 chain to 03).
        owners.TryAdd(0x01, new()); owners.TryAdd(0x02, new());
        foreach ((int root, var who) in owners)
        {
            var phases = new List<int>();
            for (int s = root; s != 0 && s != 0x7F && !phases.Contains(s);)
            {
                phases.Add(s);
                s = d.Chain(s).Next & 0x7F;
            }
            var frames = new List<int>();
            var phaseJson = new List<object>();
            foreach (int s in phases)
            {
                IReadOnlyList<T358ScriptStep> script = d.Script(s) ?? Array.Empty<T358ScriptStep>();
                foreach (T358ScriptStep st in script.Where(st => st.Kind == "frame" && !frames.Contains(st.Value))) frames.Add(st.Value);
                (int next, int subtype) = d.Chain(s);
                phaseJson.Add(new { super = s, subtype, next, script = script.Select(st => new { st.Kind, st.Frames, st.Value }) });
            }
            frames = frames.Where(m => d.BallFrame(m) is { Count: > 0 }).ToList();
            bool alternate = phases.Contains(0x1E);                            // super $1E sets $0525: odd frames use CHR page 8
            string who1 = who.Count == 0 ? "common"
                : who.Select(o => o.team).Distinct().Count() == 1 && who.Count == 6 ? TeamSlugs[who[0].team]
                : string.Join("+", who.Select(o => $"{TeamSlugs[o.team]}-{Slug(PlayerName(names, o.team, o.character))}"));
            string file = Path.Combine(outDir, "supers", $"super_{root:X2}_{who1}");
            RenderBallSheet(d, shared, frames, alternate, file + ".png", $"SUPER {root:X2} {string.Join(" ", phases.Select(p => p.ToString("X2")))}");
            File.WriteAllText(file + ".json", JsonSerializer.Serialize(new
            {
                super = root, owners = who.Select(o => new { team = o.team, slug = TeamSlugs[o.team], o.character, name = PlayerName(names, o.team, o.character) }),
                phases = phaseJson, frames, alternateRow = alternate,
                note = "frames in order of first use; script frame = (logic steps, ball metasprite); colours $1F-$22 per frame (1A $9F00)",
            }, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"{file}.png phases {string.Join(",", phases.Select(p => p.ToString("X2")))} frames {frames.Count}");
        }
    }

    private static string Slug(string s) => new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static void RenderBallSheet(T358SpriteData d, IReadOnlyDictionary<int, byte[]> shared, List<int> frames, bool alternate, string path, string title)
    {
        var box = Bounds(frames.Select(m => d.BallFrame(m)!));
        int cw = box.Item3 - box.Item1, ch = box.Item4 - box.Item2, cellW = Math.Max(cw, 12) + Gap, cellH = ch + Label + Gap;
        int columns = Math.Max(1, Math.Min(frames.Count, Math.Max(4, 512 / cellW)));
        int rows = (frames.Count + columns - 1) / columns, variants = alternate ? 2 : 1;
        var canvas = new Canvas(Math.Max(columns * cellW, title.Length * 4 + 2), 9 + variants * rows * cellH);
        canvas.Text(1, 2, title, 220);
        for (int v = 0; v < variants; v++)
            for (int i = 0; i < frames.Count; i++)
            {
                int m = frames[i];
                int cx = (i % columns) * cellW, cy = 9 + (v * rows + i / columns) * cellH;
                canvas.Text(cx + 1, cy, m.ToString("X2") + (v == 1 ? "'" : ""));
                byte[] effect = d.BallEffectColours(m, v == 1 ? 0x30 : 0);
                Paint(canvas, d, d.BallFrame(m)!, cx - box.Item1, cy + Label - box.Item2, p => d.BallTileOffset(m, p.Tile, v == 1),
                    n => BallRow(shared, effect, n));
            }
        Png.SaveRgba(canvas.Rgba, canvas.W, canvas.H, path);
    }

    // The ball's own palette is row 0 ($83C0[12] = 0); its pixels use slots 1, 2 and 12-15 only (checked over all 255 frames).
    private static byte[][] BallRow(IReadOnlyDictionary<int, byte[]> shared, byte[] effect, int fixedRow)
    {
        var row = new byte[16][];
        for (int i = 0; i < 16; i++) row[i] = new byte[] { 255, 0, 255 };     // magenta: a slot the ball frames do not use
        row[1] = shared[0x31]; row[2] = shared[0x32];
        for (int i = 0; i < 4; i++) row[12 + i] = Group(shared, effect, Groups[fixedRow % 4][i]);
        return row;
    }
}

/// <summary>3 x 5 font for labels (hex digits, a few capitals).</summary>
public static class TinyFont
{
    private static readonly Dictionary<char, string> Rows = new()
    {
        ['0'] = "###|#.#|#.#|#.#|###", ['1'] = ".#.|##.|.#.|.#.|###", ['2'] = "###|..#|###|#..|###", ['3'] = "###|..#|.##|..#|###",
        ['4'] = "#.#|#.#|###|..#|..#", ['5'] = "###|#..|###|..#|###", ['6'] = "###|#..|###|#.#|###", ['7'] = "###|..#|.#.|.#.|.#.",
        ['8'] = "###|#.#|###|#.#|###", ['9'] = "###|#.#|###|..#|###", ['A'] = "###|#.#|###|#.#|#.#", ['B'] = "##.|#.#|##.|#.#|##.",
        ['C'] = "###|#..|#..|#..|###", ['D'] = "##.|#.#|#.#|#.#|##.", ['E'] = "###|#..|###|#..|###", ['F'] = "###|#..|###|#..|#..",
        ['G'] = "###|#..|#.#|#.#|###", ['H'] = "#.#|#.#|###|#.#|#.#", ['I'] = "###|.#.|.#.|.#.|###", ['J'] = "..#|..#|..#|#.#|###",
        ['K'] = "#.#|##.|#..|##.|#.#", ['L'] = "#..|#..|#..|#..|###", ['M'] = "#.#|###|###|#.#|#.#", ['N'] = "##.|#.#|#.#|#.#|#.#",
        ['O'] = "###|#.#|#.#|#.#|###", ['P'] = "###|#.#|###|#..|#..", ['R'] = "##.|#.#|##.|#.#|#.#", ['S'] = "###|#..|###|..#|###",
        ['T'] = "###|.#.|.#.|.#.|.#.", ['U'] = "#.#|#.#|#.#|#.#|###", ['W'] = "#.#|#.#|###|###|#.#", ['X'] = "#.#|#.#|.#.|#.#|#.#",
        ['Y'] = "#.#|#.#|.#.|.#.|.#.", ['Z'] = "###|..#|.#.|#..|###", ['\''] = ".#.|.#.|...|...|...", [' '] = "...|...|...|...|...",
    };

    public static string[] Glyph(char c) => (Rows.TryGetValue(char.ToUpperInvariant(c), out string? r) ? r : "...|...|...|...|...").Split('|');
}
