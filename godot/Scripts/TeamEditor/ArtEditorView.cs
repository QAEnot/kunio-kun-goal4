using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.TeamEditor;

/// <summary>
/// E7.v: the team editor's graphics tab (research/notes/SPRITE_TEMPLATE.md): a character's player frames with the team's art (heads
/// editable, bodies locked and dimmed) or the emblem; pencil, eraser, fill, picker; undo/redo; the character's five colours and the
/// emblem's colours; export and import of the PNG template.
/// </summary>
public partial class ArtEditorView : VBoxContainer
{
    public enum Tool { Pencil, Eraser, Fill, Picker }

    private const int UndoLimit = 64;

    private readonly Strings _text;
    private T358SpriteImage? _image;
    private int _body;
    private bool _editable;
    private IReadOnlyList<int> _frames = Array.Empty<int>();
    private readonly List<byte[]> _undo = new(), _redo = new();
    private byte[] _palette = new byte[256 * 3];
    private ArtCell? _cell;

    private OptionButton _character = null!;
    private SpinBox _frame = null!, _zoom = null!;
    private Label _frameId = null!, _hint = null!;
    private readonly Dictionary<Tool, Button> _tools = new();
    private Button _undoButton = null!, _redoButton = null!, _importButton = null!;
    private HBoxContainer _swatches = null!;
    private ArtCanvas _canvas = null!;
    private FileDialog _export = null!, _import = null!;

    public ArtEditorView(Strings text) { _text = text; }

    /// <summary>The art shown (edited in place), or null without a sprite image.</summary>
    public TeamArt? Art { get; private set; }

    /// <summary>The art was changed since <see cref="ShowArt"/>.</summary>
    public bool ArtDirty { get; private set; }

    /// <summary>The tool of a click on the canvas.</summary>
    public Tool Current { get; set; } = Tool.Pencil;

    /// <summary>The colour slot the pencil and fill draw (1-15).</summary>
    public int Slot { get; set; } = 7;

    /// <summary>Character 0-5, or 6 for the emblem.</summary>
    public int Character => _character.Selected;

    /// <summary>The player frame shown.</summary>
    public int FrameId => _frames.Count == 0 ? -1 : _frames[(int)_frame.Value];

    /// <summary>Raised on every change of the art.</summary>
    public event Action? Changed;

    /// <summary>Raised with a message for the status line.</summary>
    public event Action<string>? Message;

    public override void _Ready()
    {
        var bar = new HBoxContainer();
        _character = new OptionButton();
        for (int c = 0; c < TeamArt.Characters; c++) _character.AddItem(_text.Format("editor.art.character", c + 1));
        _character.AddItem(_text["editor.art.emblem"]);
        _character.ItemSelected += _ => Redraw();
        bar.AddChild(_character);
        bar.AddChild(new Label { Text = _text["editor.art.frame"] });
        _frame = new SpinBox { MinValue = 0, MaxValue = 0, Step = 1 };
        _frame.ValueChanged += _ => Redraw();
        bar.AddChild(_frame);
        _frameId = new Label();
        bar.AddChild(_frameId);
        bar.AddChild(new Label { Text = "  " + _text["editor.art.zoom"] });
        _zoom = new SpinBox { MinValue = 2, MaxValue = 12, Value = 6, Step = 1 };
        _zoom.ValueChanged += _ => Redraw();
        bar.AddChild(_zoom);
        AddChild(bar);

        var tools = new HFlowContainer();
        var group = new ButtonGroup();
        foreach (Tool t in Enum.GetValues<Tool>())
        {
            var b = new Button { Text = _text["editor.art." + t.ToString().ToLowerInvariant()], ToggleMode = true, ButtonGroup = group, ButtonPressed = t == Current };
            b.Pressed += () => Current = t;
            tools.AddChild(b);
            _tools[t] = b;
        }
        _undoButton = Button(tools, "editor.art.undo", () => Undo());
        _redoButton = Button(tools, "editor.art.redo", () => Redo());
        tools.AddChild(new VSeparator());
        Button(tools, "editor.art.export", () => _export.PopupCentered(new Vector2I(800, 500)));
        _importButton = Button(tools, "editor.art.import", () => _import.PopupCentered(new Vector2I(800, 500)));
        AddChild(tools);

        _swatches = new HBoxContainer();
        AddChild(_swatches);
        _hint = new Label { Modulate = new Color(0.75f, 0.75f, 0.75f), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        AddChild(_hint);
        var work = new HBoxContainer();
        _canvas = new ArtCanvas(this) { CustomMinimumSize = new Vector2(72 * 6, 64 * 6) };
        work.AddChild(_canvas);
        work.AddChild(new VSeparator());
        Animations = new AnimationView(this, _text);
        work.AddChild(Animations);
        AddChild(work);

        _export = new FileDialog { FileMode = FileDialog.FileModeEnum.SaveFile, Access = FileDialog.AccessEnum.Filesystem, Filters = new[] { "*.png" } };
        _export.FileSelected += Export;
        AddChild(_export);
        _import = new FileDialog { FileMode = FileDialog.FileModeEnum.OpenFile, Access = FileDialog.AccessEnum.Filesystem, Filters = new[] { "*.png" } };
        _import.FileSelected += Import;
        AddChild(_import);
        Redraw();
    }

    private Button Button(Container box, string key, Action pressed)
    {
        var b = new Button { Text = _text[key] };
        b.Pressed += pressed;
        box.AddChild(b);
        return b;
    }

    /// <summary>Shows <paramref name="art"/> (bodies, flags of classic team <paramref name="bodyTeam"/>); clears undo.</summary>
    public void ShowArt(T358SpriteImage? image, TeamArt? art, int bodyTeam, bool editable)
    {
        _image = image;
        Art = art;
        _body = bodyTeam;
        _editable = editable && art != null;
        ArtDirty = false;
        _undo.Clear();
        _redo.Clear();
        _frames = image == null ? Array.Empty<int>() : TeamArtSheet.EditorFrames(image);   // E27.k: no body-less frame
        if (_frame != null) Redraw();
    }

    internal void Redraw()
    {
        if (_frame == null) return;
        _frame.MaxValue = Math.Max(0, _frames.Count - 1);
        bool emblem = Character == TeamArt.Characters;
        _frame.Editable = !emblem;
        _frameId.Text = emblem || FrameId < 0 ? "" : $"${FrameId:X2}";
        foreach (Button b in _tools.Values) b.Disabled = !_editable;
        _undoButton.Disabled = !_editable || _undo.Count == 0;
        _redoButton.Disabled = !_editable || _redo.Count == 0;
        _importButton.Disabled = !_editable;
        _hint.Text = Art == null ? _text["editor.art.no_image"] : _editable ? _text["editor.art.hint"] : _text["editor.art.readonly"];
        if (Art != null && _image != null)
        {
            _palette = TeamArtSheet.Palette(_image, Art);
            _cell = emblem || FrameId < 0 ? null : TeamArtSheet.Layout(_image, Art, _body, Character, FrameId);
        }
        else _cell = null;
        Swatches();
        float zoom = (float)_zoom.Value;
        _canvas.CustomMinimumSize = emblem ? new Vector2(TeamArt.EmblemSize, TeamArt.EmblemSize) * zoom : new Vector2(TeamArtSheet.CellWidth, TeamArtSheet.CellHeight) * zoom;
        _canvas.QueueRedraw();
        Animations?.Refresh();
    }

    // The slots of the current view: a character's 15 (7-11 its own colours, editable), or the emblem's (3-15 editable).
    private void Swatches()
    {
        foreach (Node n in _swatches.GetChildren()) { _swatches.RemoveChild(n); n.QueueFree(); }
        if (Art == null) return;
        bool emblem = Character == TeamArt.Characters;
        for (int s = 1; s < 16; s++)
        {
            int slot = s, index = emblem ? TeamArtSheet.EmblemIndex + s : 16 * Character + s;
            bool own = emblem ? s >= 3 : s >= 7 && s <= 11;
            var box = new VBoxContainer();
            var pick = new Button { Text = s == Slot ? "▼" : s.ToString(), CustomMinimumSize = new Vector2(30, 0), Disabled = !_editable };
            pick.Pressed += () => { Slot = slot; Redraw(); };
            box.AddChild(pick);
            if (own)
            {
                var colour = new ColorPickerButton { Color = Colour(index), CustomMinimumSize = new Vector2(30, 24), EditAlpha = false, Disabled = !_editable };
                colour.PopupClosed += () => SetColour(slot, colour.Color);
                box.AddChild(colour);
            }
            else box.AddChild(new ColorRect { Color = Colour(index), CustomMinimumSize = new Vector2(30, 24) });
            _swatches.AddChild(box);
        }
    }

    private void SetColour(int slot, Color c)
    {
        if (Art == null || !_editable) return;
        Push();
        byte[] rgb = { (byte)c.R8, (byte)c.G8, (byte)c.B8 };
        if (Character == TeamArt.Characters) rgb.CopyTo(Art.EmblemColours, (slot - 3) * 3);
        else rgb.CopyTo(Art.Colours[Character], (slot - 7) * 3);
        Edited();
    }

    internal Color Colour(int index) => Color.Color8(_palette[index * 3], _palette[index * 3 + 1], _palette[index * 3 + 2]);

    internal ArtCell? Cell => _cell;

    internal float Zoom => (float)(_zoom?.Value ?? 6);

    internal bool Emblem => Character == TeamArt.Characters;

    internal T358SpriteImage? Image => _image;

    internal int Body => _body;

    /// <summary>E7.r: the animation panel beside the canvas.</summary>
    public AnimationView Animations { get; private set; } = null!;

    /// <summary>E7.r: shows player frame <paramref name="m"/> in the canvas (false when the frame has no head to draw).</summary>
    public bool ShowFrame(int m)
    {
        int i = _frames is List<int> list ? list.IndexOf(m) : -1;
        if (i < 0) return false;
        if (Emblem) _character.Select(0);
        _frame.Value = i;
        Redraw();
        return true;
    }

    private void Push()
    {
        _undo.Add(Art!.ToBytes());
        if (_undo.Count > UndoLimit) _undo.RemoveAt(0);
        _redo.Clear();
    }

    private void Edited()
    {
        ArtDirty = true;
        Redraw();
        Changed?.Invoke();
    }

    /// <summary>Undoes the last stroke or colour change.</summary>
    public bool Undo() => Step(_undo, _redo);

    /// <summary>Redoes the last undone change.</summary>
    public bool Redo() => Step(_redo, _undo);

    private bool Step(List<byte[]> from, List<byte[]> to)
    {
        if (Art == null || from.Count == 0 || !_editable) return false;
        to.Add(Art.ToBytes());
        Restore(from[^1]);
        from.RemoveAt(from.Count - 1);
        Edited();
        return true;
    }

    private void Restore(byte[] bytes)
    {
        TeamArt a = TeamArt.Parse(bytes);
        for (int c = 0; c < TeamArt.Characters; c++) { a.Heads[c].CopyTo(Art!.Heads[c], 0); a.Colours[c].CopyTo(Art.Colours[c], 0); }
        a.Emblem.CopyTo(Art!.Emblem, 0);
        a.EmblemColours.CopyTo(Art.EmblemColours, 0);
    }

    /// <summary>Starts a stroke (one undo step) at a canvas pixel.</summary>
    internal void Begin(int x, int y)
    {
        if (Art == null || !_editable) return;
        if (Current == Tool.Picker) { Pick(x, y); return; }
        Push();
        Apply(x, y);
    }

    /// <summary>Continues a stroke (pencil, eraser) at a canvas pixel.</summary>
    internal void Drag(int x, int y)
    {
        if (Art == null || !_editable || Current is Tool.Fill or Tool.Picker) return;
        Apply(x, y);
    }

    // One tool use at canvas pixel (x, y): heads through the frame's ownership map, the emblem directly.
    private void Apply(int x, int y)
    {
        int slot = Current == Tool.Eraser ? 0 : Slot;
        if (Emblem)
        {
            if (x < 0 || y < 0 || x >= TeamArt.EmblemSize || y >= TeamArt.EmblemSize) return;
            if (Current == Tool.Fill) Flood(x, y, TeamArt.EmblemSize, TeamArt.EmblemSize, i => Art!.Emblem[i], (i, v) => Art!.Emblem[i] = (byte)v, _ => true, slot);
            else Art!.Emblem[y * TeamArt.EmblemSize + x] = (byte)slot;
            Edited();
            return;
        }
        if (_cell == null || x < 0 || y < 0 || x >= TeamArtSheet.CellWidth || y >= TeamArtSheet.CellHeight) return;
        int c = Character;
        int Get(int i) => _cell.Head[i] is var h and >= 0 ? Art!.HeadPixel(c, h >> 6, h >> 3 & 7, h & 7) : -1;
        void Set(int i, int v) { int h = _cell.Head[i]; Art!.SetHeadPixel(c, h >> 6, h >> 3 & 7, h & 7, v); }
        int k = y * TeamArtSheet.CellWidth + x;
        if (_cell.Head[k] < 0) { Message?.Invoke(_text["editor.art.locked"]); return; }
        if (Current == Tool.Fill) Flood(x, y, TeamArtSheet.CellWidth, TeamArtSheet.CellHeight, Get, Set, i => _cell.Head[i] >= 0, slot);
        else Set(k, slot);
        Edited();
    }

    // 4-way flood fill of the pixels equal to the start's (read before writing: a tile shown twice in a frame stays consistent).
    private static void Flood(int x, int y, int w, int h, Func<int, int> get, Action<int, int> set, Func<int, bool> open, int value)
    {
        int start = y * w + x, from = get(start);
        if (from == value) return;
        var seen = new bool[w * h];
        var todo = new Stack<int>();
        var hit = new List<int>();
        todo.Push(start);
        while (todo.Count > 0)
        {
            int i = todo.Pop();
            if (seen[i] || !open(i) || get(i) != from) continue;
            seen[i] = true;
            hit.Add(i);
            int px = i % w, py = i / w;
            if (px > 0) todo.Push(i - 1);
            if (px < w - 1) todo.Push(i + 1);
            if (py > 0) todo.Push(i - w);
            if (py < h - 1) todo.Push(i + w);
        }
        foreach (int i in hit) set(i, value);
    }

    private void Pick(int x, int y)
    {
        int slot = -1;
        if (Emblem && x >= 0 && y >= 0 && x < TeamArt.EmblemSize && y < TeamArt.EmblemSize) slot = Art!.Emblem[y * TeamArt.EmblemSize + x];
        else if (!Emblem && _cell != null && x >= 0 && y >= 0 && x < TeamArtSheet.CellWidth && y < TeamArtSheet.CellHeight)
        {
            int v = _cell.Index[y * TeamArtSheet.CellWidth + x];
            slot = v >= TeamArtSheet.BodyIndex ? v - TeamArtSheet.BodyIndex : v & 15;
        }
        if (slot <= 0) return;
        Slot = slot;
        Redraw();
    }

    private void Export(string path)
    {
        if (Art == null || _image == null) return;
        try
        {
            File.WriteAllBytes(path, TeamArtSheet.Export(_image, Art, _body));
            Message?.Invoke(_text.Format("editor.art.exported", path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Message?.Invoke(_text.Format("editor.save_failed", e.Message)); }
    }

    /// <summary>Imports a template PNG over the art (one undo step); false with the problems in the status line.</summary>
    public bool Import(byte[] png)
    {
        if (Art == null || _image == null || !_editable) return false;
        var problems = new List<ArtProblem>();
        TeamArt? result = TeamArtSheet.Import(_image, Art, _body, png, problems);
        if (result == null)
        {
            Message?.Invoke(_text.Format("editor.art.problems", problems.Count) + "\n" + string.Join("\n", problems.Take(8).Select(Describe)));
            return false;
        }
        Push();
        Restore(result.ToBytes());
        Edited();
        Message?.Invoke(_text["editor.art.imported"]);
        return true;
    }

    private void Import(string path)
    {
        try { Import(File.ReadAllBytes(path)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Message?.Invoke(_text.Format("editor.save_failed", e.Message)); }
    }

    private string Describe(ArtProblem p) => p.Kind switch
    {
        ArtProblemKind.BadImage => _text.Format("editor.art.bad_image", p.Detail),
        ArtProblemKind.BadIndex when p.Character < 0 => _text.Format("editor.art.bad_emblem", p.X, p.Y),
        ArtProblemKind.BadIndex => _text.Format("editor.art.bad_index", p.Character + 1, $"{p.Frame:X2}", p.X, p.Y),
        _ => _text.Format("editor.art.conflict", p.Character + 1, $"{p.Frame:X2}", p.X, p.Y),
    };
}

/// <summary>E7.v: the zoomed frame or emblem of <see cref="ArtEditorView"/>; locked body pixels dimmed.</summary>
public partial class ArtCanvas : Control
{
    private readonly ArtEditorView _view;
    private bool _down;

    public ArtCanvas(ArtEditorView view) { _view = view; MouseFilter = MouseFilterEnum.Stop; }

    public override void _Draw()
    {
        float z = _view.Zoom;
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.19f, 0.2f, 0.25f));
        if (_view.Art is not { } art) return;
        if (_view.Emblem)
        {
            for (int y = 0; y < TeamArt.EmblemSize; y++)
                for (int x = 0; x < TeamArt.EmblemSize; x++)
                {
                    int s = art.Emblem[y * TeamArt.EmblemSize + x];
                    if (s != 0) DrawRect(new Rect2(x * z, y * z, z, z), _view.Colour(TeamArtSheet.EmblemIndex + s));
                }
            return;
        }
        if (_view.Cell is not { } cell) return;
        for (int y = 1; y < TeamArtSheet.CellHeight; y++)
            for (int x = 1; x < TeamArtSheet.CellWidth; x++)
            {
                int k = y * TeamArtSheet.CellWidth + x, v = cell.Index[k];
                if (v == 0) { if (cell.Head[k] >= 0) DrawRect(new Rect2(x * z, y * z, z, z), new Color(0.26f, 0.28f, 0.34f)); continue; }
                Color c = _view.Colour(v);
                if (cell.Head[k] < 0) c = c.Darkened(0.45f);
                DrawRect(new Rect2(x * z, y * z, z, z), c);
            }
        Vector2 anchor = new Vector2(TeamArtSheet.AnchorX, TeamArtSheet.AnchorY) * z;
        DrawLine(anchor - new Vector2(4, 0), anchor + new Vector2(4, 0), Colors.Yellow);
        DrawLine(anchor - new Vector2(0, 4), anchor + new Vector2(0, 4), Colors.Yellow);
    }

    public override void _GuiInput(InputEvent e)
    {
        float z = _view.Zoom;
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            _down = b.Pressed;
            if (b.Pressed) _view.Begin((int)(b.Position.X / z), (int)(b.Position.Y / z));
        }
        else if (e is InputEventMouseMotion m && _down) _view.Drag((int)(m.Position.X / z), (int)(m.Position.Y / z));
    }
}
