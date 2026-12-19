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
/// Edits shared head tiles, individual player bodies, emblems and private skill frames with indexed paint layers.
/// See research/notes/SPRITE_TEMPLATE.md for the indexed palette and PNG layout.
/// </summary>
public partial class ArtEditorView : VBoxContainer
{
    public enum Tool { Pencil, Eraser, Fill, Picker, Line, Rectangle, Ellipse, Select, Replace }

    private const int UndoLimit = 64;

    private readonly Strings _text;
    private T358SpriteImage? _image;
    private int _body;
    private bool _editable;
    private IReadOnlyList<int> _frames = Array.Empty<int>();
    private readonly bool _frameMode;
    private readonly int[] _ink = Enumerable.Repeat(7, TeamArt.Characters + 1).ToArray();
    private readonly int[] _second = Enumerable.Repeat(1, TeamArt.Characters + 1).ToArray();
    private readonly List<Snapshot> _undo = new(), _redo = new();
    private readonly byte[] _palette = new byte[256 * 3];
    private readonly List<Color> _recent = new();
    private byte[]? _copied;
    private ArtCell? _cell;
    private OptionButton _character = null!;
    private SpinBox _frame = null!, _zoom = null!;
    private Label _frameId = null!, _hint = null!, _info = null!, _cursor = null!;
    private readonly Dictionary<Tool, Button> _tools = new();
    private Tool _returnTool;
    private Button _undoButton = null!, _redoButton = null!, _importButton = null!, _save = null!;
    private CheckBox _grid = null!, _closeUp = null!;
    private ArtCanvas _canvas = null!;
    private FileDialog _export = null!, _import = null!;
    private bool _canSave, _inStroke;
    private sealed record Snapshot(int Character, int Frame, int Layer, bool Keeper, byte[] Bytes);

    public ArtEditorView(Strings text, bool frameMode = false) { _text = text; _frameMode = frameMode; }

    public TeamArt? Art { get; private set; }
    public bool ArtDirty { get; private set; }
    public Tool Current { get; private set; } = Tool.Pencil;
    public int Slot => _ink[Character];
    public int Character => _character.Selected;
    public int FrameId => _frames.Count == 0 ? -1 : _frames[(int)_frame.Value];
    internal byte[]? FramePixels { get; private set; }
    internal bool ShowGrid => _grid.ButtonPressed;
    internal bool CanPaint => _editable && !_editing;
    internal int PictureWidth => Emblem ? TeamArt.EmblemSize : TeamArtSheet.CellWidth;
    internal int PictureHeight => Emblem ? TeamArt.EmblemSize : TeamArtSheet.CellHeight;
    public event Action? Changed;
    public event Action<string>? Message;
    internal event Action? SaveRequested;
    internal event Action? PreviewChanged;

    private string T(string key) => _text["editor.art." + key];
    private static TNode Put<TNode>(Node box, TNode item) where TNode : Node
    {
        box.AddChild(item);
        return item;
    }

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);
        var bar = Put(this, new HFlowContainer());
        _character = Put(bar, new OptionButton { Disabled = _frameMode });
        for (int c = 0; c < TeamArt.Characters; c++) _character.AddItem(_text.Format("editor.art.character", c + 1));
        if (!_frameMode) _character.AddItem(T("emblem"));
        _character.ItemSelected += _ => SwitchTarget();
        Put(bar, new Label { Text = T("frame"), Visible = !_frameMode });
        _frame = Put(bar, new SpinBox { MinValue = 0, MaxValue = 0, Step = 1, Visible = !_frameMode });
        _frame.ValueChanged += _ => { ResetSelection(); Redraw(); };
        _frameId = Put(bar, new Label { Visible = !_frameMode });
        Put(bar, new Label { Text = T("zoom") });
        _zoom = Put(bar, new SpinBox { MinValue = 2, MaxValue = 32, Value = 6, Step = 1 });
        _zoom.ValueChanged += _ => _canvas.Fit();
        _grid = Put(bar, new CheckBox { Text = T("grid"), ButtonPressed = true });
        _grid.Toggled += _ => _canvas.QueueRedraw();
        _save = Button(bar, "editor.moves.save", () => SaveRequested?.Invoke());
        _save.Visible = !_frameMode;
        var tools = Put(this, new HFlowContainer());
        var group = new ButtonGroup();
        foreach (Tool t in Enum.GetValues<Tool>())
        {
            string key = T(t.ToString().ToLowerInvariant());
            var b = Put(tools, new Button { Text = key, ToggleMode = true, ButtonGroup = group, ButtonPressed = t == Current,
                TooltipText = $"{key}  [{"BEGILROMD"[(int)t]}]" });
            b.AddThemeFontSizeOverride("font_size", 15);
            b.Pressed += () => SelectTool(t);
            _tools[t] = b;
        }
        var options = Put(this, new HFlowContainer());
        BuildOptions(options);
        _undoButton = Button(options, "editor.art.undo", () => Undo());
        _undoButton.TooltipText = "Ctrl+Z";
        _redoButton = Button(options, "editor.art.redo", () => Redo());
        _redoButton.TooltipText = "Ctrl+Y";
        _closeUp = Put(options, new CheckBox { Text = T("focus_head"), ButtonPressed = !_frameMode, TooltipText = T("focus_tip") });
        _closeUp.Toggled += _ => Redraw();
        if (_frameMode) BuildFrameTools(options);
        BuildLayers();
        var work = Put(this, new HFlowContainer());
        work.AddThemeConstantOverride("h_separation", 14);
        var pair = Put(work, new HBoxContainer());
        pair.AddThemeConstantOverride("separation", 12);
        var left = Put(pair, new VBoxContainer());
        var clip = Put(left, new Control { CustomMinimumSize = new Vector2(432, 384), ClipContents = true });
        _canvas = Put(clip, new ArtCanvas(this) { CustomMinimumSize = clip.CustomMinimumSize });
        if (_frameMode) BuildOnion(left);
        else BuildStrip(left);
        _cursor = Put(left, new Label { Text = T("sample_hint"), Modulate = EditorTheme.Muted });
        _cursor.AddThemeFontSizeOverride("font_size", 14);
        _hint = Put(left, new Label { Modulate = EditorTheme.Muted, AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(286, 0) });
        _hint.AddThemeFontSizeOverride("font_size", 14);
        var files = Put(left, new HFlowContainer { Visible = !_frameMode });
        Button(files, "editor.art.export", () => _export.PopupCentered(new Vector2I(800, 500)));
        _importButton = Button(files, "editor.art.import", () => _import.PopupCentered(new Vector2I(800, 500)));
        _info = Put(left, new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Modulate = new Color("ffdc86") });
        BuildPalette(pair);
        if (!_frameMode)
        {
            Animations = Put(work, new AnimationView(this, _text));
            _export = Put(this, new FileDialog { FileMode = FileDialog.FileModeEnum.SaveFile, Access = FileDialog.AccessEnum.Filesystem, Filters = ["*.png"] });
            _export.FileSelected += Export;
            _import = Put(this, new FileDialog { FileMode = FileDialog.FileModeEnum.OpenFile, Access = FileDialog.AccessEnum.Filesystem, Filters = ["*.png"] });
            _import.FileSelected += Import;
        }
        VisibilityChanged += () =>
        {
            if (IsVisibleInTree()) { UpdateOptions(); return; }
            _canvas.EndStroke();
            CancelPaste();
            _hover = 0;
            if (_editing) EndColour(false);
        };
        Redraw();
    }

    private Button Button(Container box, string key, Action pressed)
    {
        var b = Put(box, new Button { Text = _text[key] });
        b.Pressed += pressed;
        return b;
    }

    internal void SetDirty(bool dirty) { _canSave = dirty; UpdateTools(); }

    internal void Notify(string message)
    {
        _info.Text = message;
        Message?.Invoke(message);
    }

    private void UpdateTools()
    {
        foreach (var b in _tools.Values) b.Disabled = !CanPaint || LayerHidden;
        _undoButton.Disabled = !CanPaint || _undo.Count == 0;
        _redoButton.Disabled = !CanPaint || _redo.Count == 0;
        _importButton.Disabled = !CanPaint;
        _save.Disabled = !CanPaint || !_canSave;
        _character.Disabled = _frameMode || _editing;
        UpdateOptions();
        UpdateLayerButtons();
    }

    public void ShowArt(T358SpriteImage? image, TeamArt? art, int bodyTeam, bool editable)
    {
        _editing = false;
        _image = image;
        Art = art;
        _body = bodyTeam;
        _editable = editable && art != null;
        ArtDirty = false;
        _undo.Clear();
        _redo.Clear();
        _frames = image == null || _frameMode ? Array.Empty<int>() : TeamArtSheet.EditorFrames(image);
        SwitchTarget();
    }

    internal void OpenFrame(ArtEditorView source, int character, byte[] pixels, byte[]? layers = null)
    {
        _skillLayers = layers == null ? new PixelLayers { Base = pixels.ToArray() } : PixelLayers.DecodeFrame(layers);
        _clipboard = source._clipboard;
        FramePixels = pixels.ToArray();
        _character.Select(character);
        ShowArt(source.Image, source.Art!.Clone(), source.Body, true);
    }

    internal void ClearFrame()
    {
        if (!CanPaint || LayerHidden || FramePixels == null || Plane is not { } pixels || !pixels.Any(p => p != 0)) return;
        AlterLayers(() => Array.Clear(pixels));
    }

    internal void SelectTarget(int character)
    {
        if (_editing || _frameMode) return;
        _character.Select(character);
        SwitchTarget();
    }

    private void SwitchTarget()
    {
        _keeper.SetPressedNoSignal(Character == TeamArt.Characters - 1);
        _solo.SetPressedNoSignal(false);
        _layer = BaseLayer;
        ResetSelection();
        _info.Text = "";
        _hover = 0;
        Redraw();
    }

    private string BaseHint() => Art == null ? T("no_image") : !_editable ? T("readonly")
        : T(LayerHidden ? "hidden_hint" : Active != null ? "overlay_hint" : _layer == BodyLayer ? "body_hint"
            : _frameMode ? "frame_hint" : Emblem ? "emblem_hint" : "hint");

    internal void Redraw()
    {
        _frame.MaxValue = Math.Max(0, _frames.Count - 1);
        _frame.Editable = !Emblem;
        _frameId.Text = Emblem || FrameId < 0 ? "" : $"${FrameId:X2}";
        if (Art != null && _image != null) TeamArtSheet.Palette(_image, Art).CopyTo(_palette, 0);
        RefreshLayers();
        _closeUp.Visible = Head;
        _zoom.Editable = !CloseUp;
        _zoom.TooltipText = _zoom.GetLineEdit().TooltipText = CloseUp ? T("focus_tip") : T("pan");
        if (Animations != null) Animations.Visible = !Emblem;
        if (!_frameMode)
        {
            _strip.Visible = !Emblem && _frames.Count > 0;
            SelectPage((int)_frame.Value / PageSize * PageSize);
        }
        UpdateTools();
        RefreshPalette();
        RedrawPicture();
        _canvas.Fit();
    }

    private void RedrawPicture()
    {
        _cell = Emblem || FrameId < 0 || _image == null || Art == null ? null : TeamArtSheet.Layout(_image, Art, _body, Character, FrameId, Keeper, bodies: !Head || !_solo.ButtonPressed);
        RefreshComposite();
        _canvas.QueueRedraw();
        Animations?.Refresh();
        if (!_frameMode) RefreshThumbnails();
        Usage();
    }

    internal Color Colour(int index) => _editing && index == Offset + Slot ? _preview :
        Color.Color8(_palette[index * 3], _palette[index * 3 + 1], _palette[index * 3 + 2]);

    internal ArtCell? Cell => _cell;

    internal float Zoom => (float)(_zoom?.Value ?? 6);
    internal bool CloseUp => Head && _closeUp.ButtonPressed;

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

    private void Push(int? character = null)
    {
        _undo.Add(Capture(character ?? Character));
        while (_undo.Count > 1 && (_undo.Count > UndoLimit || _undo.Sum(s => (long)s.Bytes.Length) > 32L * 1024 * 1024))
            _undo.RemoveAt(0);
        _redo.Clear();
        _info.Text = "";
    }

    private Snapshot Capture(int character) => new(character, (int)_frame.Value,
        character == Character ? _layer : BaseLayer, character == Character ? Keeper : character == TeamArt.Characters - 1,
        _frameMode ? _skillLayers.EncodeFrame().Concat(Art!.Colours[character]).ToArray() : Art!.ToBytes());

    private void Edited()
    {
        ArtDirty = true;
        Redraw();
        Changed?.Invoke();
    }

    public bool Undo() => Step(_undo, _redo);
    public bool Redo() => Step(_redo, _undo);

    private bool Step(List<Snapshot> from, List<Snapshot> to)
    {
        if (Art == null || from.Count == 0 || !CanPaint || _inStroke) return false;
        var snap = from[^1];
        ResetSelection();
        _character.Select(snap.Character);
        _frame.SetValueNoSignal(snap.Frame);
        to.Add(Capture(snap.Character) with { Keeper = snap.Keeper });
        _keeper.SetPressedNoSignal(snap.Keeper);
        _layer = snap.Layer;
        if (_frameMode)
        {
            int length = snap.Bytes.Length - TeamArt.ColourBytes;
            _skillLayers = PixelLayers.DecodeFrame(snap.Bytes.AsSpan(0, length));
            snap.Bytes.AsSpan(length).CopyTo(Art.Colours[Character]);
        }
        else Art.Restore(snap.Bytes);
        from.RemoveAt(from.Count - 1);
        _info.Text = "";
        Edited();
        return true;
    }

    internal void SelectTool(Tool tool)
    {
        if (!CanPaint) return;
        ResetSelection();
        if (tool == Tool.Picker && Current != Tool.Picker)
            _returnTool = Current is Tool.Eraser or Tool.Select ? Tool.Pencil : Current;
        Current = tool;
        _tools[tool].ButtonPressed = true;
        UpdateOptions();
    }

    internal bool OpenPixel(int k) => !LayerHidden && (!Head || _cell?.Head[k] >= 0);

    internal int IndexAt(int k)
    {
        if (_solo.Visible && _solo.ButtonPressed && !LayerHidden) return InkIndex(LayerSlot(k));
        if (_frameMode) return FramePixels == null ? 0 : InkIndex(FramePixels[k]);
        if (Emblem) return InkIndex(_badgePreview[k]);
        return _cell?.Index[k] ?? 0;
    }

    internal void DescribePixel(int k)
    {
        int s = k < 0 || Art == null ? 0 : IndexAt(k) & 15;
        _cursor.Text = k < 0 ? T("sample_hint") : $"{k % PictureWidth}, {k / PictureWidth}   " +
            (s == 0 ? T("transparent") : $"#{s}   {Hex(Colour(Offset + s))}") +
            (OpenPixel(k) ? "" : "   · " + T("locked_short"));
    }

    internal void Pick(int k)
    {
        if (Art == null || k < 0 || k >= PictureWidth * PictureHeight || _editing) return;
        int slot = IndexAt(k) & 15;
        if (slot > 0) Choose(slot);
    }

    internal void FinishStroke() => _inStroke = false;

    internal void Paint(int k)
    {
        if (!CanPaint || !Inside(k)) return;
        if (Current == Tool.Picker) { Pick(k); return; }
        if (!OpenPixel(k))
        {
            if (!_inStroke) _info.Text = T(LayerHidden ? "hidden_hint" : "locked");
            return;
        }
        int source = LayerSlot(k);
        if (Current == Tool.Replace)
        {
            var changes = new Dictionary<int, int>();
            for (int i = 0; i < PictureWidth * PictureHeight; i++)
                if (OpenPixel(i) && LayerSlot(i) == source) changes[i] = Slot;
            CommitPixels(changes, stroke: true);
        }
        else if (Current == Tool.Fill)
        {
            var changes = new Dictionary<int, int>();
            Flood(k % PictureWidth, k / PictureWidth, PictureWidth, PictureHeight, LayerSlot,
                (i, v) => changes[i] = v, OpenPixel, Slot);
            CommitPixels(changes, stroke: true);
        }
        else PaintSegment(k, k);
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

    private void Export(string path)
    {
        if (Art == null || _image == null) return;
        try
        {
            File.WriteAllBytes(path, TeamArtSheet.Export(_image, Art, _body));
            Notify(_text.Format("editor.art.exported", path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Notify(_text.Format("editor.save_failed", e.Message)); }
    }

    /// <summary>Imports a template PNG over the art (one undo step); false with the problems in the status line.</summary>
    public bool Import(byte[] png)
    {
        if (Art == null || _image == null || !CanPaint || _frameMode) return false;
        var problems = new List<ArtProblem>();
        TeamArt? result = TeamArtSheet.Import(_image, Art, _body, png, problems);
        if (result == null)
        {
            Notify(_text.Format("editor.art.problems", problems.Count) + "\n" + string.Join("\n", problems.Take(8).Select(Describe)));
            return false;
        }
        Push();
        Art.Restore(result.ToBytes());
        Edited();
        Notify(_text["editor.art.imported"]);
        return true;
    }

    private void Import(string path)
    {
        try { Import(File.ReadAllBytes(path)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Notify(_text.Format("editor.save_failed", e.Message)); }
    }

    private string Describe(ArtProblem p) => p.Kind switch
    {
        ArtProblemKind.BadImage => _text.Format("editor.art.bad_image", p.Detail),
        ArtProblemKind.BadIndex when p.Character < 0 => _text.Format("editor.art.bad_emblem", p.X, p.Y),
        ArtProblemKind.BadIndex => _text.Format("editor.art.bad_index", p.Character + 1, $"{p.Frame:X2}", p.X, p.Y),
        _ => _text.Format("editor.art.conflict", p.Character + 1, $"{p.Frame:X2}", p.X, p.Y),
    };
}
