using System;
using System.IO;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Video;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private readonly VBoxContainer _tileTools = new() { Visible = false }, _templates = new() { Visible = false };
    private readonly SpinBox _tileNumber = new() { MaxValue = 255 };
    private readonly OptionButton _tilePalette = new();
    private readonly ColorRect _tileInk = new() { CustomMinimumSize = new Vector2(26, 0) };
    private readonly Control _grid = new() { CustomMinimumSize = Vector2.One * 200,
        SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseDefaultCursorShape = CursorShape.Cross };
    private StadiumPreview Map => _maps[(FieldSurface)_surface.Selected];
    private int TileStart => StadiumArt.AtlasIndex((int)_tileNumber.Value, _tilePalette.Selected, 0, 0);

    private void BuildTiles(Node inspector, Node main)
    {
        inspector.AddChild(_tileTools);
        Options(_tilePalette, _ => ChangeTile(), "P1", "P2", "P3", "P4");
        _tileNumber.ValueChanged += _ => ChangeTile();
        var row = Row(_tileTools, new Label { Text = L("Тайл", "Tile") }, _tileNumber, _tilePalette, _tileInk);
        AddButton(row, L("Вернуть", "Restore"), () =>
        {
            Snapshot();
            for (int y = 0; y < 8; y++) Array.Clear(_draft.Tiles, TileStart + y * 512, 8);
            Edit();
        });
        AddButton(_tileTools, L("Редактор пикселей…", "Pixel editor…"), OpenTilePixels);
        _tileTools.AddChild(_grid);
        _grid.Draw += () =>
        {
            if (!_maps.TryGetValue((FieldSurface)_surface.Selected, out var map)) return;
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                int i = TileStart + y * 512 + x;
                byte ink = _draft.Tiles[i];
                if (ink == 0) ink = (byte)(map.Atlas[i] + 1);
                _grid.DrawRect(new Rect2(x * 25, y * 25, 24, 24), NesColour(ink));
            }
        };
        bool drawing = false, erase = false, first = false;
        _grid.GuiInput += e =>
        {
            if (e is InputEventMouseButton b && b.ButtonIndex is MouseButton.Left or MouseButton.Right)
            {
                drawing = first = b.Pressed;
                erase = b.ButtonIndex == MouseButton.Right;
            }
            if (!drawing || e is not InputEventMouse mouse) return;
            var point = (Vector2I)(mouse.Position / 25).Floor();
            if ((uint)point.X >= 8 || (uint)point.Y >= 8) return;
            if (first) Snapshot();
            first = false;
            _draft.Tiles[TileStart + point.Y * 512 + point.X] = erase ? (byte)0 : _canvas.Ink;
            Edit();
            _grid.QueueRedraw();
        };
        _canvas.SelectTile = p =>
        {
            int index = Map.TileAt(p.X, p.Y);
            _tileNumber.Value = index / 4096 * 16 + (index % 128) / 8;
            _tilePalette.Selected = index % 512 / 128;
            _canvas.TileOrigin = new(p.X & ~7, p.Y & ~7);
            _grid.QueueRedraw();
        };
        main.AddChild(_templates);
        main.MoveChild(_templates, _pngTools.GetIndex() + 1);
        _templates.AddChild(new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = L("Выберите тайл на трибуне. В сетке ЛКМ рисует, ПКМ стирает. Меняются все повторы в выбранной палитре.",
                "Pick a tile on the stand. Left paints, right erases. All copies in this palette change.") });
        TemplateRow(false);
        TemplateRow(true);
    }

    private void ChangeTile()
    {
        _canvas.TileOrigin = null;
        _canvas.QueueRedraw();
        _grid.QueueRedraw();
    }

    private void TileMode(bool enabled)
    {
        _layer.Disabled = _canvas.TileMode = _tileTools.Visible = _templates.Visible = enabled;
        if (!enabled) return;
        _paintTools.Visible = _clearPaint.Visible = _pngTools.Visible = _paintHint.Visible = false;
        _role.Selected = 0;
        Swatch();
        _layer.Selected = 1;
        LayerChanged();
        RenderPreview();
        _canvas.SelectTile(_canvas.TileOrigin ?? new Vector2I(8, 8));
    }

    private void TemplateRow(bool full)
    {
        var row = Row(_templates, new Label { Text = full ? L("Фон 512×240", "Map 512×240") : L("Тайлы 512×128", "Tiles 512×128"),
            CustomMinimumSize = new Vector2(132, 0) });
        void FileButton(string label, bool save, bool edited)
        {
            var dialog = new FileDialog { Access = FileDialog.AccessEnum.Filesystem, Filters = new[] { "*.png ; PNG" },
                FileMode = save ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile };
            AddChild(dialog);
            dialog.FileSelected += path => Try(() =>
            {
                if (save)
                {
                    File.WriteAllBytes(path, Template(full, edited));
                    Message(L("PNG сохранён в ", "PNG saved to ") + path);
                }
                else
                {
                    if (new FileInfo(path).Length > MaxPng) throw new InvalidDataException("PNG > 4 MiB");
                    ImportTemplate(File.ReadAllBytes(path), full);
                }
            });
            AddButton(row, label, () =>
            {
                if (save) dialog.CurrentFile = full ? "stands-template.png" : edited ? "stands-edited.png" : "stands-tiles.png";
                dialog.PopupCenteredRatio(0.75f);
            }).TooltipText = save ? label : L("Заменить слой отличиями от исходного PNG", "Replace layer with differences from the original PNG");
        }
        FileButton(L("Шаблон PNG", "Template PNG"), true, false);
        if (!full) FileButton(L("Мои тайлы", "My tiles"), true, true);
        FileButton(L("Загрузить", "Import"), false, false);
    }

    private byte[] Template(bool full, bool edited = false)
    {
        var data = (full ? Map.OriginalStands : Map.Atlas).ToArray();
        if (edited)
            for (int i = 0; i < data.Length; i++)
                if (_draft.Tiles[i] != 0) data[i] = (byte)(_draft.Tiles[i] - 1);
        var rgb = new byte[data.Length * 3];
        new NesPalette(KunioSession.Palette!).ToRgb(data, rgb);
        using var image = Image.CreateFromData(512, data.Length / 512, false, Image.Format.Rgb8, rgb);
        return image.SavePngToBuffer();
    }

    private void ImportTemplate(byte[] bytes, bool full)
    {
        var (_, pixels) = DecodePng(bytes, full, template: true);
        Snapshot();
        pixels.CopyTo(full ? _draft.Stands : _draft.Tiles, 0);
        Edit();
    }

    private void SmokeTiles()
    {
        ObjectMode(false);
        TileMode(true);
        var atlas = Template(false);
        var background = Template(true);
        if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } dir)
        {
            File.WriteAllBytes(Path.Combine(dir, "stands-tiles.png"), atlas);
            File.WriteAllBytes(Path.Combine(dir, "stands-template.png"), background);
        }
        ImportTemplate(atlas, false);
        ImportTemplate(background, true);
        if (_draft.Tiles.Any(v => v != 0) || _draft.Stands.Any(v => v != 0))
            throw new InvalidOperationException("Stand template round trip");
        _canvas.SmokeDrag(new(8, 8), default);
        int start = Map.TileAt(8, 8);
        if (TileStart != start) throw new InvalidOperationException("Stand tile picker");
        byte ink = Map.Atlas[start] == 0x26 ? (byte)0x12 : (byte)0x27;
        OpenTilePixels();
        var mask = new bool[64];
        mask[0] = true;
        PaintMask(mask, ink);
        ApplyAnimation();
        if (_draft.Tiles[start] != ink || _draft.Tiles.Count(p => p != 0) != 1)
            throw new InvalidOperationException("Tile pixel editor");
        Restore(_undo, _redo);
        _canvas.Ink = ink;
        using var press = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = new Vector2(4, 4) };
        _grid.EmitSignal(Control.SignalName.GuiInput, press);
        press.Pressed = false;
        _grid.EmitSignal(Control.SignalName.GuiInput, press);
        RenderPreview();
        if (_pixels[8 * 512 + 8] != ink - 1) throw new InvalidOperationException("Tile preview");
        var edited = Template(false, true);
        Restore(_undo, _redo);
        if (_draft.Tiles[start] != 0) throw new InvalidOperationException("Tile undo");
        ImportTemplate(edited, false);
        if (_draft.Tiles[start] != ink) throw new InvalidOperationException("Tile import");
        Restore(_undo, _redo);
        TileMode(false);
        ObjectMode(true);
        GD.Print("STADIUM TILES OK");
    }
}
