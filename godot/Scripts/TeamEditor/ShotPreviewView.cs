using System;
using System.Collections.Generic;
using Godot;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Core.Shots;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

/// <summary>
/// E7.q: draws a <see cref="ShotPath"/> from Core: the field from above (X, Y) and from the side (X, height), the goal line, the kick
/// point and the ball's frames coloured by the running link's subtype (research/notes/SHOT_DATA.md §4).
/// E27.c: animated: at <see cref="Tick"/> the kicker (<see cref="Kicker"/>) plays its kick and, from <see cref="Launch"/> on, the ball
/// flies along the path with its own frames as the match draws them (<see cref="BallSprite"/>), its shadow on the ground; the view from
/// above shows the ball as the game does (lifted by its height). The path stays drawn faded.
/// </summary>
public partial class ShotPreviewView : Control
{
    private const int MinX = 0x1E0, MaxX = 0x3A0, MinY = 0x70, MaxY = 0xF0, MaxZ = 0xA0, KickerBehind = 10;

    private static readonly Color[] SubtypeColors =
    {
        new(0.85f, 0.85f, 0.85f), new(0.95f, 0.45f, 0.35f), new(0.95f, 0.75f, 0.3f), new(1f, 0.35f, 0.8f), new(0.4f, 0.8f, 1f),
        new(0.6f, 0.6f, 0.6f), new(0.7f, 0.5f, 1f), new(0.45f, 0.9f, 0.5f), new(0.3f, 0.55f, 1f), new(1f, 0.95f, 0.45f),
    };

    private ShotPath? _path;
    private readonly Dictionary<(byte, byte, byte), Color[]> _looks = new();
    private readonly Dictionary<(byte, byte, byte), List<ObjectPixel>> _pixels = new();

    /// <summary>The path drawn, or null for an empty view.</summary>
    public ShotPath? Path
    {
        get => _path;
        set { _path = value; QueueRedraw(); }
    }

    /// <summary>E27.c: the ball's look (null: the path only).</summary>
    public BallSprite? Ball { get; set; }

    /// <summary>E27.h: a custom super's own art: while a custom id runs (from $31) the ball is drawn from the look the script wrote.</summary>
    public SuperArt? Art { get; set; }

    /// <summary>E27.h: a click on the timeline asks for a path frame.</summary>
    public event Action<int>? Seek;

    private const float TimelineHeight = 18;

    // Phase colours of the timeline (index = phase number in the path).
    private static readonly Color[] PhaseColors =
    {
        new(0.95f, 0.55f, 0.3f), new(0.35f, 0.7f, 1f), new(0.6f, 0.9f, 0.4f), new(0.9f, 0.45f, 0.9f), new(1f, 0.85f, 0.35f),
        new(0.5f, 0.95f, 0.9f), new(0.85f, 0.85f, 0.85f),
    };

    /// <summary>E27.h: the path's phases (runs of the same super id): first and last frame, id.</summary>
    public static List<(int From, int To, byte Super)> Phases(ShotPath path)
    {
        var runs = new List<(int, int, byte)>();
        int start = 0;
        for (int f = 1; f <= path.Frames.Count; f++)
        {
            if (f < path.Frames.Count && path.Frames[f].Super == path.Frames[start].Super) continue;
            runs.Add((start, f - 1, path.Frames[start].Super));
            start = f;
        }
        return runs;
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_path is not { Frames.Count: > 0 } path || _tick < 0) return;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } b && b.Position.Y >= Size.Y - TimelineHeight)
        {
            int frame = (int)Math.Clamp(b.Position.X / Math.Max(1f, Size.X) * path.Frames.Count, 0, path.Frames.Count - 1);
            Seek?.Invoke(frame);
            AcceptEvent();
        }
    }

    /// <summary>E27.c: the NES colours (192 bytes RGB) of the ball's palette indices.</summary>
    public byte[]? NesColours { get; set; }

    /// <summary>E27.c: the kicker's cell at a tick (null: none) and its colours.</summary>
    public Func<int, ArtCell?>? Kicker { get; set; }

    public Func<int, Color>? KickerColour { get; set; }

    /// <summary>E27.c: the tick the ball leaves the foot (the path's frame 0 is drawn at this tick).</summary>
    public int Launch { get; set; }

    /// <summary>E27.c: the tick shown; -1 draws the whole path without the animation.</summary>
    public int Tick
    {
        get => _tick;
        set { _tick = value; QueueRedraw(); }
    }

    private int _tick = -1;

    /// <summary>The path frame shown at <see cref="Tick"/> (-1 before the launch).</summary>
    public int Frame => _path is { } p && _tick >= Launch ? Math.Min(_tick - Launch, p.Frames.Count - 1) : -1;

    /// <summary>A subtype's colour, for the legend.</summary>
    public static Color SubtypeColor(int subtype) => SubtypeColors[subtype % SubtypeColors.Length];

    public override void _Draw()
    {
        float w = Size.X, h = Size.Y - (_tick >= 0 ? TimelineHeight + 4 : 0), gap = 8;
        float half = (w - gap) / 2;
        var top = new Rect2(0, 0, half, h);
        var side = new Rect2(half + gap, 0, half, h);
        var field = new Color(0.16f, 0.32f, 0.18f);
        DrawRect(top, field);
        DrawRect(side, new Color(0.14f, 0.18f, 0.26f));
        float scale = top.Size.X / (MaxX - MinX);
        Vector2 Top(int x, int y) => new(top.Position.X + (x - MinX) * top.Size.X / (MaxX - MinX), top.Position.Y + (y - MinY) * top.Size.Y / (MaxY - MinY));
        Vector2 Side(int x, int z) => new(side.Position.X + (x - MinX) * side.Size.X / (MaxX - MinX), side.End.Y - 6 - Math.Max(0, z) * (side.Size.Y - 12) / MaxZ);
        var line = new Color(1, 1, 1, 0.6f);
        DrawLine(Top(ShotPreview.GoalRight, MinY), Top(ShotPreview.GoalRight, MaxY), line, 2);
        DrawLine(Side(MinX, 0), Side(MaxX, 0), line, 1);
        DrawLine(Side(ShotPreview.GoalRight, 0), Side(ShotPreview.GoalRight, MaxZ), line, 2);
        if (_path is not { } path || path.Frames.Count == 0) return;
        bool animated = _tick >= 0;
        float fade = animated ? 0.35f : 1f;
        if (!animated)
        {
            DrawCircle(Top(ShotPreview.KickX, ShotPreview.KickY), 4, Colors.White);
            DrawCircle(Side(ShotPreview.KickX, ShotPreview.KickZ), 4, Colors.White);
        }
        Vector2 lastTop = Top(ShotPreview.KickX, ShotPreview.KickY), lastSide = Side(ShotPreview.KickX, ShotPreview.KickZ);
        foreach (ShotFrame f in path.Frames)
        {
            Color c = SubtypeColor(f.Subtype);
            c.A = fade;
            Vector2 t = Top(f.X, f.Y), s = Side(f.X, f.Z);
            DrawLine(lastTop, t, c, 2);
            DrawLine(lastSide, s, c, 2);
            if (!animated) { DrawCircle(t, 2, c); DrawCircle(s, 2, c); }
            lastTop = t; lastSide = s;
        }
        if (!animated) return;
        DrawTimeline(path);

        if (Kicker?.Invoke(_tick) is { } cell && KickerColour is { } colour)
        {
            DrawCell(cell, Top(ShotPreview.KickX - KickerBehind, ShotPreview.KickY), scale, colour);
            DrawCell(cell, Side(ShotPreview.KickX - KickerBehind, 0), scale, colour);
        }
        int i = Frame;
        ShotFrame b = i >= 0 ? path.Frames[i] : path.Frames[0];
        int bx = i >= 0 ? b.X : ShotPreview.KickX, by = i >= 0 ? b.Y : ShotPreview.KickY, bz = i >= 0 ? b.Z : 0;
        var shadow = new Color(0, 0, 0, 0.45f);
        DrawEllipse(Top(bx, by), 5 * scale, 2.5f * scale, shadow);
        DrawEllipse(Side(bx, 0), 5 * scale, 2f * scale, shadow);
        DrawBall(b, Top(bx, by) - new Vector2(0, Math.Max(0, bz) * scale), scale);
        DrawBall(b, Side(bx, bz), scale);
    }

    // E27.h: the phases as coloured runs along the frames, the shown frame as a white mark; the run of a link whose ball is not drawn
    // (no look, e.g. Cameroon's vanishing ball) striped.
    private void DrawTimeline(ShotPath path)
    {
        float y = Size.Y - TimelineHeight, w = Size.X, n = path.Frames.Count;
        DrawRect(new Rect2(0, y, w, TimelineHeight), new Color(0.1f, 0.1f, 0.12f));
        var runs = Phases(path);
        var font = ThemeDB.FallbackFont;
        var order = new List<byte>();
        foreach ((int from, int to, byte super) in runs)
        {
            if (!order.Contains(super)) order.Add(super);
            int k = order.IndexOf(super);
            float x0 = from / n * w, x1 = (to + 1) / n * w;
            DrawRect(new Rect2(x0, y + 1, Math.Max(1, x1 - x0 - 1), TimelineHeight - 2), PhaseColors[k % PhaseColors.Length] * new Color(1, 1, 1, 0.75f));
            string label = super >= SuperTable.FirstId ? (k + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : $"${super:X2}";
            if (x1 - x0 > 28) DrawString(font, new Vector2(x0 + 3, y + TimelineHeight - 4), label, HorizontalAlignment.Left, -1, 12, Colors.Black);
        }
        int i = Frame;
        if (i >= 0)
        {
            float x = (i + 0.5f) / n * w;
            DrawRect(new Rect2(x - 1, y - 2, 3, TimelineHeight + 2), Colors.White);
        }
    }

    private void DrawEllipse(Vector2 centre, float rx, float ry, Color colour)
    {
        var points = new Vector2[16];
        for (int k = 0; k < points.Length; k++)
        {
            float a = k * Mathf.Tau / points.Length;
            points[k] = centre + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
        }
        DrawColoredPolygon(points, colour);
    }

    // The ball at its point (bottom centre), as the match draws it; without a look a white dot.
    private void DrawBall(ShotFrame f, Vector2 at, float scale)
    {
        if (Art != null && f.Super >= SuperTable.FirstId)
        {
            if (f.Animation >= Art.Looks.Count) return;
            foreach (SuperPixel p in Art.Looks[f.Animation])
                DrawRect(new Rect2(at + new Vector2(p.X, p.Y) * scale, scale, scale), Color.Color8(p.R, p.G, p.B));
            return;
        }
        if (Ball == null || NesColours == null) { DrawCircle(at - new Vector2(0, 4 * scale), 4 * scale, Colors.White); return; }
        var key = (f.Animation, f.SpriteSet, f.Bank);
        if (!_pixels.TryGetValue(key, out List<ObjectPixel>? pixels))
        {
            pixels = new List<ObjectPixel>();
            Ball.Pixels(f.Animation, f.SpriteSet, f.Bank, pixels);
            var colours = new Color[pixels.Count];
            for (int k = 0; k < pixels.Count; k++)
            {
                int c = (pixels[k].Colour & 0x3F) * 3;
                colours[k] = Color.Color8(NesColours[c], NesColours[c + 1], NesColours[c + 2]);
            }
            _pixels[key] = pixels;
            _looks[key] = colours;
        }
        Color[] look = _looks[key];
        for (int k = 0; k < pixels.Count; k++)
            DrawRect(new Rect2(at + new Vector2(pixels[k].X, pixels[k].Y) * scale, scale, scale), look[k]);
    }

    // A player cell with its anchor (object position) at the point.
    // E27.j: the cell is stored facing left (the developer, 2026-12-15: the kick faced away from the goal); the kicker faces the goal
    // on the right, so it is mirrored in X as the match mirrors a player (piece at -dx-8, tile flipped: offset u -> -u-1).
    private void DrawCell(ArtCell cell, Vector2 at, float scale, Func<int, Color> colour)
    {
        for (int y = 1; y < TeamArtSheet.CellHeight; y++)
            for (int x = 1; x < TeamArtSheet.CellWidth; x++)
            {
                int v = cell.Index[y * TeamArtSheet.CellWidth + x];
                if (v == 0) continue;
                DrawRect(new Rect2(at + new Vector2(TeamArtSheet.AnchorX - x - 1, y - TeamArtSheet.AnchorY) * scale, scale, scale), colour(v));
            }
    }
}
