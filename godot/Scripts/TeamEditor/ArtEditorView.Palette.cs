using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.TeamEditor;

public partial class ArtEditorView
{
    private readonly List<Swatch> _tiles = new(), _history = new();
    private Swatch _main = null!, _alternate = null!, _darker = null!, _lighter = null!;
    private VBoxContainer _browse = null!, _player = null!, _badge = null!, _pickerBox = null!;
    private HBoxContainer _copyBar = null!, _recentRow = null!;
    private Button _edit = null!, _paste = null!, _copy = null!, _swap = null!, _apply = null!;
    private Label _active = null!, _usage = null!, _scope = null!, _historyLabel = null!;
    private ColorPicker _picker = null!;
    private LineEdit _hex = null!;
    private CheckBox _highlight = null!;
    private int _hover;
    private bool _editing, _updating;
    private Color _preview;
    private int Offset => Emblem ? TeamArtSheet.EmblemIndex : Character * 16;
    private bool Own(int slot) => Emblem ? slot is >= 3 and <= 15 : slot is >= 7 and <= 11;
    private static string Hex(Color c) => "#" + c.ToHtml(false).ToUpperInvariant();
    internal int Highlight => _editing ? 0 : _hover > 0 ? _hover : _highlight.ButtonPressed ? Slot : 0;
    internal bool EditingColour => _editing;
    internal int Secondary => _second[Character];

    // The full colour rectangle is the button. A number is an identifier, never a separate target.
    private partial class Swatch : Button
    {
        public int Index;
        private Color _colour;
        private bool _selected, _secondary;

        public Swatch(int width = 50, int height = 37)
        {
            CustomMinimumSize = new Vector2(width, height);
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            MouseDefaultCursorShape = CursorShape.PointingHand;
            MouseEntered += QueueRedraw;
            MouseExited += QueueRedraw;
        }

        public void SetInk(Color colour, bool selected = false, bool secondary = false)
        {
            _colour = colour;
            _selected = selected;
            _secondary = secondary;
            QueueRedraw();
        }

        public override void _Draw()
        {
            var r = new Rect2(Vector2.Zero, Size);
            DrawRect(r.Grow(-2), _colour);
            if (_selected || IsHovered() || HasFocus() || _secondary)
            {
                DrawRect(r.Grow(-2), Colors.Black, false, 2);
                DrawRect(r.Grow(-1), _selected ? Colors.White : _secondary ? new Color("ffcd64") : EditorTheme.Accent, false, 2);
            }
            if (Index > 0)
            {
                DrawRect(new Rect2(4, Size.Y - 19, 20, 16), new Color("111929df"));
                DrawString(GetThemeDefaultFont(), new Vector2(4, Size.Y - 6), Index.ToString(), HorizontalAlignment.Center, 20, 12, Colors.White);
            }
            if (_selected)
            {
                var p = new Vector2(Size.X - 12, 12);
                DrawCircle(p, 8, Colors.White);
                DrawLine(p + new Vector2(-4, 0), p + new Vector2(-1, 3), EditorTheme.Background, 2);
                DrawLine(p + new Vector2(-1, 3), p + new Vector2(4, -3), EditorTheme.Background, 2);
            }
        }
    }

    private void BuildPalette(Container parent)
    {
        var col = Put(parent, new VBoxContainer { CustomMinimumSize = new Vector2(298, 0), SizeFlagsHorizontal = SizeFlags.ShrinkBegin });
        col.AddThemeConstantOverride("separation", 6);
        Label Small(Container box, string text) => Put(box, new Label { Text = text, Modulate = EditorTheme.Muted,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(285, 0) });
        var top = Put(col, new HBoxContainer());
        Put(top, new Label { Text = T("palette"), SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _edit = Button(top, "editor.art.edit_colour", () => BeginColour());
        var row = Put(col, new HBoxContainer());
        _main = Put(row, new Swatch(50, 42) { TooltipText = T("primary") });
        _main.Pressed += () => Choose(Slot);
        _swap = Put(row, new Button { Text = "⇄  X", TooltipText = T("swap") });
        _swap.Pressed += Swap;
        _alternate = Put(row, new Swatch(45, 37) { TooltipText = T("secondary") });
        _alternate.Pressed += Swap;
        _active = Put(row, new Label { CustomMinimumSize = new Vector2(100, 0) });
        _scope = Small(col, "");
        _scope.AddThemeFontSizeOverride("font_size", 14);
        _scope.CustomMinimumSize = new Vector2(285, 40);
        _browse = Put(col, new VBoxContainer());
        _player = Put(_browse, new VBoxContainer());
        _badge = Put(_browse, new VBoxContainer());
        Group(_player, "own", [7, 8, 9, 10, 11]);
        Group(_player, "shared", [1, 2, 3, 4, 5, 6, 12, 13, 14, 15]);
        Group(_badge, "own_emblem", Enumerable.Range(3, 13));
        Group(_badge, "shared", [1, 2]);
        _highlight = Put(_browse, new CheckBox { Text = T("highlight") });
        _highlight.Toggled += _ => _canvas.QueueRedraw();
        _usage = Small(_browse, "");
        _usage.AddThemeFontSizeOverride("font_size", 14);
        _copyBar = Put(_browse, new HBoxContainer());
        _copy = Button(_copyBar, "editor.art.copy", CopyPalette);
        _copy.TooltipText = T("copy_tip");
        _paste = Button(_copyBar, "editor.art.paste", () => PastePalette());
        _paste.TooltipText = T("paste_tip");
        var tip = Small(_browse, T("choose_hint"));
        tip.AddThemeFontSizeOverride("font_size", 14);

        _pickerBox = Put(col, new VBoxContainer { Visible = false });
        _picker = Put(_pickerBox, new ColorPicker { EditAlpha = false, SamplerVisible = false,
            ColorModesVisible = false, SlidersVisible = false, HexVisible = false, PresetsVisible = false,
            PickerShape = ColorPicker.PickerShapeType.HsvRectangle });
        _picker.ColorChanged += c => { if (!_updating) PreviewColour(c, picker: false); };
        var inputs = Put(_pickerBox, new HBoxContainer());
        Put(inputs, new Label { Text = "HEX" });
        _hex = Put(inputs, new LineEdit { MaxLength = 7, PlaceholderText = "#RRGGBB", CustomMinimumSize = new Vector2(108, 0) });
        _hex.TextChanged += PreviewHex;
        _hex.TextSubmitted += _ => EndColour(true);
        _darker = Put(inputs, new Swatch(46, 34) { TooltipText = T("darker") });
        _lighter = Put(inputs, new Swatch(46, 34) { TooltipText = T("lighter") });
        _darker.Pressed += () => PreviewColour(_preview.Darkened(0.20f));
        _lighter.Pressed += () => PreviewColour(_preview.Lightened(0.20f));
        _historyLabel = Small(_pickerBox, T("recent"));
        _recentRow = Put(_pickerBox, new HBoxContainer());
        for (int i = 0; i < 5; i++)
        {
            int index = i;
            var chip = Put(_recentRow, new Swatch(42, 28));
            chip.Pressed += () => PreviewColour(_recent[index]);
            _history.Add(chip);
        }
        var actions = Put(_pickerBox, new HBoxContainer());
        Button(actions, "editor.art.cancel", () => EndColour(false));
        _apply = Button(actions, "editor.art.apply", () => EndColour(true));
        _apply.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    private void Group(Container parent, string title, IEnumerable<int> slots)
    {
        var heading = Put(parent, new Label { Text = T(title) });
        heading.AddThemeFontSizeOverride("font_size", 15);
        var grid = Put(parent, new GridContainer { Columns = 5 });
        foreach (int i in slots)
        {
            var tile = Put(grid, new Swatch { Index = i });
            tile.Pressed += () => Choose(i);
            tile.GuiInput += input =>
            {
                if (input is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
                {
                    Choose(i, secondary: true);
                    tile.AcceptEvent();
                }
            };
            tile.MouseEntered += () => FocusSlot(i);
            tile.MouseExited += () => FocusSlot(0);
            _tiles.Add(tile);
        }
    }

    private void FocusSlot(int slot)
    {
        _hover = slot;
        Usage();
        _canvas.QueueRedraw();
    }

    private void Usage()
    {
        if (Art == null) { _usage.Text = ""; return; }
        int slot = _hover > 0 ? _hover : Slot, count = 0;
        for (int k = 0; k < PictureWidth * PictureHeight; k++)
            if ((IndexAt(k) & 15) == slot) count++;
        _usage.Text = _text.Format("editor.art.usage", slot, count);
    }

    private void RefreshPalette()
    {
        bool ready = Art != null;
        _player.Visible = !Emblem;
        _badge.Visible = Emblem;
        _browse.Visible = !_editing && ready;
        _pickerBox.Visible = _editing;
        _edit.Visible = !_editing;
        _edit.Disabled = !CanPaint || !Own(Slot);
        _copyBar.Visible = !Emblem && !_frameMode;
        _paste.Disabled = !CanPaint || _copied == null;
        _copy.Disabled = !ready;
        _main.Disabled = _alternate.Disabled = _swap.Disabled = !ready || _editing;
        _scope.Text = !ready ? "" : !_editable ? T("readonly") : Own(Slot) ? T(Emblem ? "scope_emblem" : "scope_player")
            : T(!Emblem && Slot is >= 3 and <= 6 ? "scope_kit" : "scope_fixed");
        _scope.Modulate = _editing ? EditorTheme.Accent : EditorTheme.Muted;
        var active = Colour(Offset + Slot);
        _main.Index = Slot;
        _main.SetInk(active);
        _alternate.Index = Secondary;
        _alternate.SetInk(Colour(Offset + Secondary));
        _active.Text = $"№ {Slot}\n{Hex(active)}";
        foreach (var tile in _tiles)
        {
            var c = Colour(Offset + tile.Index);
            tile.TooltipText = $"№ {tile.Index}   {Hex(c)}\n" + T(Own(tile.Index) ? "own_tip" : "shared_tip");
            tile.SetInk(c, tile.Index == Slot, tile.Index == Secondary);
        }
    }

    internal void Choose(int slot, bool secondary = false)
    {
        if (Art == null || _editing || slot is < 1 or > 15) return;
        _canvas.EndStroke();
        if (secondary) _second[Character] = slot;
        else
        {
            _ink[Character] = slot;
            if (Current == Tool.Eraser) SelectTool(Tool.Pencil);
            else if (Current == Tool.Picker) SelectTool(_returnTool);
        }
        Remember(Colour(Offset + slot));
        RefreshPalette();
        FocusSlot(0);
    }

    internal void Swap()
    {
        if (Art == null || _editing) return;
        int previous = Slot;
        Choose(Secondary);
        _second[Character] = previous;
        RefreshPalette();
    }

    private void Remember(Color color)
    {
        _recent.RemoveAll(c => Hex(c) == Hex(color));
        _recent.Insert(0, color);
        if (_recent.Count > 5) _recent.RemoveAt(5);
    }

    internal bool BeginColour()
    {
        if (!CanPaint || !Own(Slot)) return false;
        _canvas.EndStroke();
        var original = Colour(Offset + Slot);
        _editing = true;
        _hover = 0;
        _historyLabel.Visible = _recentRow.Visible = _recent.Count > 0;
        for (int i = 0; i < _history.Count; i++)
        {
            _history[i].Visible = i < _recent.Count;
            if (!_history[i].Visible) continue;
            _history[i].TooltipText = Hex(_recent[i]);
            _history[i].SetInk(_recent[i]);
        }
        UpdateTools();
        PreviewColour(original);
        PreviewChanged?.Invoke();
        return true;
    }

    internal void PreviewHex(string value)
    {
        if (!_editing || _updating) return;
        string rgb = value.StartsWith('#') ? value.Substring(1) : value;
        bool valid = rgb.Length == 6 && rgb.All(Uri.IsHexDigit);
        _apply.Disabled = !valid;
        _hex.Modulate = valid ? Colors.White : Colors.LightSalmon;
        if (valid) PreviewColour(new Color(rgb), hex: false);
    }

    private void PreviewColour(Color c, bool picker = true, bool hex = true)
    {
        if (!_editing) return;
        _updating = true;
        _preview = Color.Color8((byte)c.R8, (byte)c.G8, (byte)c.B8);
        if (picker) _picker.Color = _preview;
        if (hex) _hex.Text = Hex(_preview);
        _hex.Modulate = Colors.White;
        _apply.Disabled = false;
        _darker.SetInk(_preview.Darkened(0.20f));
        _lighter.SetInk(_preview.Lightened(0.20f));
        _updating = false;
        RefreshPalette();
        _canvas.QueueRedraw();
        if (!_frameMode) _film.QueueRedraw();
        Animations?.Refresh();
    }

    internal void EndColour(bool apply)
    {
        if (!_editing || (apply && _apply.Disabled)) return;
        _editing = false;
        if (apply && _editable && Art != null && Own(Slot) && Colour(Offset + Slot) != _preview)
        {
            Push();
            var colours = Emblem ? Art.EmblemColours : Art.Colours[Character];
            int i = (Slot - (Emblem ? 3 : 7)) * 3;
            colours[i] = (byte)_preview.R8;
            colours[i + 1] = (byte)_preview.G8;
            colours[i + 2] = (byte)_preview.B8;
            Remember(_preview);
            Edited();
        }
        else Redraw();
        PreviewChanged?.Invoke();
    }

    internal void CopyPalette()
    {
        if (Art == null || Emblem || _editing) return;
        _copied = Art.Colours[Character].ToArray();
        _paste.Disabled = !CanPaint;
        _info.Text = _text.Format("editor.art.copied", Character + 1);
    }

    internal bool PastePalette() => _copied != null && !Emblem && SetPlayerColours(Character, _copied);

    internal bool SetPlayerColours(int character, byte[] colours)
    {
        if (!CanPaint || Art == null || colours.Length != TeamArt.ColourBytes ||
            (uint)character >= TeamArt.Characters || colours.AsSpan().SequenceEqual(Art.Colours[character])) return false;
        Push(character);
        colours.CopyTo(Art.Colours[character], 0);
        Edited();
        return true;
    }

    // Escape cancels the active edit. Closing the frame is an explicit action.
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Keycode: Key.Escape } || !IsVisibleInTree()) return;
        if (_editing) EndColour(false);
        else if (HasSelection || Pasting || _canvas.Dragging) ResetSelection();
        else return;
        GetViewport().SetInputAsHandled();
    }

    public override void _ShortcutInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key || !IsVisibleInTree() || !_editable) return;
        if (_editing) return;
        if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit || key.AltPressed) return;
        Key code = key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode;
        if (key.CtrlPressed || key.MetaPressed)
        {
            if (code == Key.C && HasSelection) CopyArea();
            else if (code == Key.V && _clipboard.Content != null) BeginPaste();
            else if (code == Key.Y || code == Key.Z && key.ShiftPressed) Redo();
            else if (code == Key.Z) Undo();
            else return;
        }
        else switch (code)
        {
            case Key.Delete when HasSelection: EraseArea(); break;
            case Key.L: SelectTool(Tool.Line); break;
            case Key.R: SelectTool(Tool.Rectangle); break;
            case Key.O: SelectTool(Tool.Ellipse); break;
            case Key.M: SelectTool(Tool.Select); break;
            case Key.D: SelectTool(Tool.Replace); break;
            case Key.X: Swap(); break;
            case Key.B: SelectTool(Tool.Pencil); break;
            case Key.E: SelectTool(Tool.Eraser); break;
            case Key.G: SelectTool(Tool.Fill); break;
            case Key.I: SelectTool(Tool.Picker); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }
}
