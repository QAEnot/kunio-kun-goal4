using System;
using Godot;
using Kunio.Game.Core.Shots;

namespace Kunio.Client.TeamEditor;

/// <summary>
/// E7.q: draws a <see cref="ShotPath"/> from Core: the field from above (X, Y) and from the side (X, height), the goal line, the kick
/// point and the ball's frames coloured by the running link's subtype (research/notes/SHOT_DATA.md §4).
/// </summary>
public partial class ShotPreviewView : Control
{
    private const int MinX = 0x1E0, MaxX = 0x3A0, MinY = 0x70, MaxY = 0xF0, MaxZ = 0xA0;

    private static readonly Color[] SubtypeColors =
    {
        new(0.85f, 0.85f, 0.85f), new(0.95f, 0.45f, 0.35f), new(0.95f, 0.75f, 0.3f), new(1f, 0.35f, 0.8f), new(0.4f, 0.8f, 1f),
        new(0.6f, 0.6f, 0.6f), new(0.7f, 0.5f, 1f), new(0.45f, 0.9f, 0.5f), new(0.3f, 0.55f, 1f), new(1f, 0.95f, 0.45f),
    };

    private ShotPath? _path;

    /// <summary>The path drawn, or null for an empty view.</summary>
    public ShotPath? Path
    {
        get => _path;
        set { _path = value; QueueRedraw(); }
    }

    /// <summary>A subtype's colour, for the legend.</summary>
    public static Color SubtypeColor(int subtype) => SubtypeColors[subtype % SubtypeColors.Length];

    public override void _Draw()
    {
        float w = Size.X, h = Size.Y, gap = 8;
        float half = (w - gap) / 2;
        var top = new Rect2(0, 0, half, h);
        var side = new Rect2(half + gap, 0, half, h);
        var field = new Color(0.16f, 0.32f, 0.18f);
        DrawRect(top, field);
        DrawRect(side, new Color(0.14f, 0.18f, 0.26f));
        Vector2 Top(int x, int y) => new(top.Position.X + (x - MinX) * top.Size.X / (MaxX - MinX), top.Position.Y + (y - MinY) * top.Size.Y / (MaxY - MinY));
        Vector2 Side(int x, int z) => new(side.Position.X + (x - MinX) * side.Size.X / (MaxX - MinX), side.End.Y - 6 - Math.Max(0, z) * (side.Size.Y - 12) / MaxZ);
        var line = new Color(1, 1, 1, 0.6f);
        DrawLine(Top(ShotPreview.GoalRight, MinY), Top(ShotPreview.GoalRight, MaxY), line, 2);
        DrawLine(Side(MinX, 0), Side(MaxX, 0), line, 1);
        DrawLine(Side(ShotPreview.GoalRight, 0), Side(ShotPreview.GoalRight, MaxZ), line, 2);
        if (_path is not { } path || path.Frames.Count == 0) return;
        DrawCircle(Top(ShotPreview.KickX, ShotPreview.KickY), 4, Colors.White);
        DrawCircle(Side(ShotPreview.KickX, ShotPreview.KickZ), 4, Colors.White);
        Vector2 lastTop = Top(ShotPreview.KickX, ShotPreview.KickY), lastSide = Side(ShotPreview.KickX, ShotPreview.KickZ);
        foreach (ShotFrame f in path.Frames)
        {
            Color c = SubtypeColor(f.Subtype);
            Vector2 t = Top(f.X, f.Y), s = Side(f.X, f.Z);
            DrawLine(lastTop, t, c, 2);
            DrawLine(lastSide, s, c, 2);
            DrawCircle(t, 2, c);
            DrawCircle(s, 2, c);
            lastTop = t; lastSide = s;
        }
    }
}
