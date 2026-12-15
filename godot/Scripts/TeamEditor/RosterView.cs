using System;
using System.Collections.Generic;
using Godot;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.TeamEditor;

/// <summary>
/// E27.a: the shown team's six characters standing (the first frame of movement $01's script, research/notes/T358-SPRITES.md "Frame
/// choice"), drawn with the team's art and the default kit by <see cref="TeamArtSheet.Layout"/>; character 5 (the goalkeeper's slot,
/// research/notes/T358-LINEUP.md) with the goalkeeper's body. The cells are cut to the union of the six frames' pixels.
/// </summary>
public partial class RosterView : HFlowContainer
{
    private const int Zoom = 2, Pad = 2;

    // Movement $01, standing: its script shows frame $00 only (movement $00's script shows frame $88, which has no record).
    private const int Standing = 0x01;

    private readonly ArtEditorView _art;
    private readonly List<(Cell Canvas, Label Name)> _cells = new();
    private Rect2I _box;

    public RosterView(ArtEditorView art) { _art = art; }

    /// <summary>The player frame drawn (movement $01's first frame, $00), or -1 without an image.</summary>
    public int Frame { get; private set; } = -1;

    public override void _Ready()
    {
        AddThemeConstantOverride("h_separation", 12);
        for (int c = 0; c < TeamArt.Characters; c++)
        {
            var box = new VBoxContainer();
            var canvas = new Cell(this, c);
            box.AddChild(canvas);
            var name = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            box.AddChild(name);
            AddChild(box);
            _cells.Add((canvas, name));
        }
    }

    /// <summary>Sets the labels (number and name per character) and redraws with the art shown in <see cref="ArtEditorView"/>.</summary>
    public void Show(IReadOnlyList<string> labels)
    {
        Frame = -1;
        if (_art.Image is { } image)
        {
            int step = 0, timer = 0;
            try { Frame = image.Tick(image.PlayerScript(Standing, 0), ref step, ref timer); }
            catch (Exception e) when (e is InvalidOperationException or IndexOutOfRangeException) { Frame = -1; }
        }
        _box = Bounds();
        for (int c = 0; c < _cells.Count; c++)
        {
            _cells[c].Name.Text = c < labels.Count ? labels[c] : "";
            _cells[c].Canvas.CustomMinimumSize = new Vector2(Math.Max(_box.Size.X, 24), Math.Max(_box.Size.Y, 24)) * Zoom;
        }
        Redraw();
    }

    /// <summary>Redraws (the art changed).</summary>
    public void Redraw()
    {
        foreach (var (canvas, _) in _cells) canvas.QueueRedraw();
    }

    internal ArtCell? Layout(int character) =>
        _art.Image is { } image && _art.Art is { } art && Frame >= 0
            ? TeamArtSheet.Layout(image, art, _art.Body, character, Frame, character == TeamArt.Characters - 1) : null;

    // The pixels any of the six cells draws, with a margin.
    private Rect2I Bounds()
    {
        int x0 = TeamArtSheet.CellWidth, y0 = TeamArtSheet.CellHeight, x1 = 0, y1 = 0;
        for (int c = 0; c < TeamArt.Characters; c++)
        {
            if (Layout(c) is not { } cell) continue;
            for (int y = 1; y < TeamArtSheet.CellHeight; y++)
                for (int x = 1; x < TeamArtSheet.CellWidth; x++)
                    if (cell.Index[y * TeamArtSheet.CellWidth + x] != 0)
                    {
                        x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y);
                    }
        }
        if (x1 < x0) return new Rect2I(0, 0, TeamArtSheet.CellWidth, TeamArtSheet.CellHeight);
        x0 = Math.Max(0, x0 - Pad); y0 = Math.Max(0, y0 - Pad);
        return new Rect2I(x0, y0, Math.Min(TeamArtSheet.CellWidth, x1 + Pad + 1) - x0, Math.Min(TeamArtSheet.CellHeight, y1 + Pad + 1) - y0);
    }

    private partial class Cell : Control
    {
        private readonly RosterView _view;
        private readonly int _character;

        public Cell(RosterView view, int character) { _view = view; _character = character; }

        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.3f, 0.55f, 0.3f));
            if (_view.Layout(_character) is not { } cell) return;
            Rect2I box = _view._box;
            float left = (Size.X - box.Size.X * Zoom) / 2;
            for (int y = box.Position.Y; y < box.End.Y; y++)
                for (int x = box.Position.X; x < box.End.X; x++)
                {
                    int v = cell.Index[y * TeamArtSheet.CellWidth + x];
                    if (v != 0) DrawRect(new Rect2(left + (x - box.Position.X) * Zoom, (y - box.Position.Y) * Zoom, Zoom, Zoom), _view._art.Colour(v));
                }
        }
    }
}
