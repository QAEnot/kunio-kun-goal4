using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Boot;
using Kunio.Client.Video;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor : VBoxContainer
{
    private Strings _text = null!;
    internal IReadOnlyList<StadiumFile> Designs => _library.Designs;
    internal Action<Guid>? SavedTest;
    private StadiumLibrary _library = null!;
    private StadiumFile _draft = new();
    private readonly List<StadiumFile> _undo = new(), _redo = new();
    private readonly Dictionary<FieldSurface, StadiumPreview> _maps = new();
    private readonly List<string> _tracks = new(), _teams = new();
    private readonly OptionButton _files = Choice(), _track = Choice(), _team = Choice();
    private readonly OptionButton _role = new(), _pattern = new(), _surface = new(), _layer = new(), _tool = new();
    private readonly LineEdit _name = new() { MaxLength = 40, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly CheckBox _preset = new();
    private readonly SpinBox[] _weather = { new(), new(), new(), new() };
    private readonly Label _status = new() { ClipText = true }, _assigned = new() { ClipText = true };
    private readonly ColorRect _swatch = new() { CustomMinimumSize = new Vector2(30, 0) };
    private readonly ConfirmationDialog _confirm = new();
    private Action? _confirmed;
    private Button _back = null!, _forward = null!, _delete = null!, _save = null!;
    private bool _dirty, _pending, _filling;
    private readonly StadiumCanvas _canvas = new()
    {
        SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true, TextureFilter = TextureFilterEnum.Nearest,
        MouseDefaultCursorShape = CursorShape.Cross
    };
    private byte[] _pixels = Array.Empty<byte>(), _rgb = Array.Empty<byte>();
    private bool Stands => _layer.Selected == 1;
    private byte[] Paint => Stands ? _draft.Stands : _draft.Field;
    private string L(string ru, string en) => _text.Language == "ru" ? ru : en;
    private static OptionButton Choice() => new() { FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };

    private static HBoxContainer Row(Node parent, params Control[] children)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        foreach (var child in children) row.AddChild(child);
        return row;
    }

    private static Button AddButton(Node parent, string text, Action action)
    {
        var b = new Button { Text = text };
        b.Pressed += action;
        parent.AddChild(b);
        return b;
    }

    private static void Options(OptionButton option, Action<int> select, params string[] labels)
    {
        foreach (var label in labels) option.AddItem(label);
        option.ItemSelected += i => select((int)i);
    }

    internal void Build(Strings text)
    {
        _text = text;
        _library = new StadiumLibrary(TeamEditorView.ModsDir);
        var bar = Row(this, _files);
        _files.ItemSelected += i =>
        {
            if (_filling) return;
            StadiumFile file = _library.Designs[(int)i];
            SelectFile();
            Switch(() => Open(file.Copy()));
        };
        AddButton(bar, L("+ Новый", "+ New"), () => Switch(() => Open(NewFile())));
        AddButton(bar, L("Копия", "Duplicate"), () => Switch(() =>
            Open(_draft.Copy() with { Id = Guid.NewGuid(), Name = NewFile().Name }, true)));
        bar.AddChild(_name);
        _name.TextChanged += _ => Edit();
        _save = AddButton(bar, L("Сохранить", "Save"), () => Try(Save));
        _delete = AddButton(bar, L("Удалить", "Delete"), () => Confirm(L("Удалить стадион ", "Delete stadium ") +
            _library.Designs.First(s => s.Id == _draft.Id).Name + "?", () => Try(() =>
            {
                _library.Remove(_draft.Id);
                Open(_library.Designs.FirstOrDefault()?.Copy() ?? NewFile());
            })));
        AddButton(bar, L("Сохранить и тестировать", "Save and test"), () => Try(() =>
        {
            Save();
            SavedTest?.Invoke(_draft.Id);
        }));
        AddChild(_confirm);
        _confirm.Confirmed += () => { var action = _confirmed; _confirmed = null; action?.Invoke(); };
        _confirm.Canceled += () => _confirmed = null;

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        AddChild(body);
        var main = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddChild(main);
        Options(_layer, i => { _role.Selected = 0; Swatch(); LayerChanged(); }, L("Поле", "Pitch"), L("Трибуны", "Stands"));
        var tools = Row(main, _layer);
        _back = AddButton(tools, L("Отменить", "Undo"), () => Restore(_undo, _redo));
        _forward = AddButton(tools, L("Повторить", "Redo"), () => Restore(_redo, _undo));
        AddButton(tools, L("Вписать", "Fit"), _canvas.Fit);
        _clearPaint = AddButton(tools, L("Очистить слой", "Clear layer"), () => { Snapshot(); Array.Clear(Paint); Edit(); });
        main.AddChild(_canvas);
        var png = _pngTools = Row(main);
        PngButton(png, false);
        PngButton(png, true);
        png.AddChild(new Label { Text = L("Только рисунок", "Paint only") });
        _canvas.BeginStroke = Snapshot;
        _canvas.Changed = Edit;
        _canvas.Pick = ink => { _role.Selected = 0; SetInk(ink); };
        _canvas.MouseExited += _canvas.QueueRedraw;
        main.AddChild(_paintHint = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = L("ЛКМ рисует   •   ПКМ берёт цвет   •   Колесо меняет масштаб   •   Зажмите колесо для перемещения",
                "Left to draw   •   Right to sample   •   Wheel to zoom   •   Middle drag to pan") });
        main.AddChild(new HSeparator());
        var assignment = Row(main, _team);
        AddButton(assignment, L("Назначить", "Assign"), () => Try(() => Assign(true)));
        AddButton(assignment, L("Сбросить", "Reset"), () => Try(() => Assign(false)));
        _team.ItemSelected += _ => Assigned();
        _assigned.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var jumpSound = new Button { Text = L("Звук трибун", "Stadium sound") };
        var shortcuts = Row(main, _assigned, jumpSound);

        var side = new VBoxContainer { CustomMinimumSize = new Vector2(388, 0) };
        body.AddChild(side);
        var tabs = new TabBar();
        tabs.AddTab(L("Рисование", "Paint"));
        tabs.AddTab(L("Объекты", "Objects"));
        tabs.AddTab(L("Тайлы", "Tiles"));
        side.AddChild(tabs);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        side.AddChild(scroll);
        tabs.TabChanged += i => { ObjectMode(i == 1); TileMode(i == 2); scroll.ScrollVertical = 0; };
        var inspector = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(inspector);
        BuildObjects(inspector);
        AddButton(shortcuts, L("+ Сектор", "+ Fans"), () =>
        {
            if (_draft.Objects.Length == StadiumFile.MaxObjects) { Message(L("Лимит объектов", "Object limit")); return; }
            tabs.CurrentTab = 1;
            _kind.Selected = (int)StadiumObjectKind.Fans;
            AddObject(StadiumObjectKind.Fans);
            scroll.ScrollVertical = 0;
        }).TooltipText = L("Добавить анимированных зрителей на текущий слой", "Add animated fans to this layer");
        BuildTiles(inspector, main);
        inspector.AddChild(_paintTools);
        Options(_tool, i => _canvas.Tool = i, L("Кисть", "Brush"), L("Ластик", "Eraser"), L("Линия", "Line"), L("Прямоугольник", "Rectangle"));
        var size = new SpinBox { MinValue = 1, MaxValue = 64, Value = _canvas.Brush, Suffix = "px" };
        size.ValueChanged += n => _canvas.Brush = (int)n;
        Row(_paintTools, _tool, size);
        Options(_role, _ => Swatch(), L("Краска", "Paint"), L("Газон", "Turf"), L("Тень", "Shade"),
            L("Разметка", "Markings"), L("Ворота", "Goal"), L("Болельщики", "Fans"), L("Борт", "Boards"));
        AddButton(Row(_paintTools, _role, _swatch), L("Исходный", "Original"), () => Colour(0));
        var palette = new GridContainer { Columns = 16 };
        palette.AddThemeConstantOverride("h_separation", 1);
        palette.AddThemeConstantOverride("v_separation", 2);
        inspector.AddChild(palette);
        for (byte i = 0; i < 64; i++)
        {
            byte ink = (byte)(i + 1);
            var chip = new ColorRect { Color = NesColour(ink), CustomMinimumSize = new Vector2(19, 23),
                TooltipText = "$" + i.ToString("X2"), MouseDefaultCursorShape = CursorShape.PointingHand };
            chip.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) SetInk(ink); };
            palette.AddChild(chip);
        }
        BuildFanGrid(inspector, scroll);
        Options(_pattern, i => { Snapshot(); _draft = _draft with { Pattern = i }; Edit(); },
            L("Исходный", "Original"), L("Полосы", "Stripes"), L("Шахматы", "Checks"), L("Диагональ", "Diagonal"));
        Row(inspector, new Label { Text = L("Рисунок поля", "Pitch pattern") }, _pattern);
        inspector.AddChild(new HSeparator());
        Row(inspector, new Label { Text = L("Музыка", "Music") }, _track);
        _track.ItemSelected += _ => Edit();
        BuildSound(inspector, scroll, jumpSound);
        _preset.Text = L("Предложить условия в минибаттле", "Suggest mini-battle settings");
        inspector.AddChild(_preset);
        _preset.Toggled += _ => { WeatherEnabled(); Edit(); };
        _surface.TooltipText = L("Без галочки покрытие используется только для предпросмотра.",
            "When unchecked this surface is used only for the preview.");
        Options(_surface, _ => { _pending = true; if (_preset.ButtonPressed) Edit(); }, text["weather.grass"], text["weather.ground"], text["weather.sand"]);
        Row(inspector, new Label { Text = text["weather.surface"] }, _surface);
        var keys = new[] { "rain", "wind", "lightning", "tornado" };
        for (int i = 0; i < 4; i++)
        {
            _weather[i].MaxValue = i < 2 ? 4 : 3;
            _weather[i].ValueChanged += _ => Edit();
            Row(inspector, new Label { Text = text["weather." + keys[i]], SizeFlagsHorizontal = SizeFlags.ExpandFill }, _weather[i]);
        }
        inspector.AddChild(new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = L("Трибуны видны после гола и в перерыве. Область табло защищена.", "Stands appear after goals and at half-time. The scoreboard is protected.") });
        _status.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var sharing = Row(this, _status);
        AddButton(sharing, L("Галерея", "Gallery"), () => BrowseStadiums());
        AddButton(sharing, L("Автор и описание…", "Author and description…"), EditCredits);
        ArchiveButton(sharing, false);
        ArchiveButton(sharing, true);
        Open(_library.For()?.Copy() ?? _library.Designs.FirstOrDefault()?.Copy() ?? NewFile());
        if (_library.Errors.Count > 0) Message(string.Join("\n", _library.Errors));
    }

    private StadiumFile NewFile()
    {
        string prefix = L("Стадион ", "Stadium ");
        int number = 1;
        while (_library.Designs.Any(s => s.Name == prefix + number) || _name.Text == prefix + number) number++;
        return new StadiumFile { Name = prefix + number };
    }

    private void SelectFile()
    {
        _files.Selected = Array.FindIndex(_library.Designs.ToArray(), d => d.Id == _draft.Id);
        if (_files.Selected < 0) _files.Text = L("Новый стадион", "New stadium");
        _delete.Disabled = _files.Selected < 0;
    }

    private void Open(StadiumFile draft, bool dirty = false)
    {
        _filling = true;
        StopSound();
        _draft = draft;
        _selectedObject = -1;
        _files.Clear();
        foreach (var file in _library.Designs) _files.AddItem(file.Name);
        SelectFile();
        _name.Text = draft.Name;
        _pattern.Selected = draft.Pattern;
        _preset.ButtonPressed = draft.Weather != null;
        var weather = draft.Weather ?? new StadiumWeather(FieldSurface.Ground, 0, 0, 0, 0);
        _surface.Selected = (int)weather.Surface;
        _weather[0].Value = weather.Rain;
        _weather[1].Value = weather.Wind;
        _weather[2].Value = weather.Lightning;
        _weather[3].Value = weather.Tornado;
        WeatherEnabled();
        RefreshOptions();
        _undo.Clear();
        _redo.Clear();
        _filling = false;
        _dirty = dirty;
        _pending = true;
        Swatch();
        Buttons();
        Message("");
    }

    private void WeatherEnabled()
    {
        foreach (var value in _weather) value.Editable = _preset.ButtonPressed;
    }

    internal void RefreshOptions()
    {
        string music = _filling || _track.Selected < 0 ? _draft.Music : _tracks[_track.Selected];
        _track.Clear();
        _tracks.Clear();
        _track.AddItem(L("Как в игре", "Game default"));
        _tracks.Add("");
        foreach (var t in Soundtrack.Library.Tracks.Values.OrderByDescending(t => t.Visible))
        {
            _track.AddItem($"{t.Album} / {t.Name}");
            _tracks.Add(t.Id);
        }
        if (!_tracks.Contains(music)) { _track.AddItem(L("Трек недоступен", "Missing track")); _tracks.Add(music); }
        _track.Selected = _tracks.IndexOf(music);
        string team = _team.Selected < 0 ? "" : _teams[_team.Selected];
        _team.Clear();
        _teams.Clear();
        _team.AddItem(L("Для всех команд", "All teams"));
        _teams.Add("");
        if (KunioSession.Content != null)
            foreach (var entry in KunioSession.Content.Teams.Entries)
            {
                _team.AddItem(entry.Name(_text));
                _teams.Add(entry.StableId);
            }
        _team.Selected = Math.Max(0, _teams.IndexOf(team));
        Assigned();
        RefreshObjects();
        _pending = true;
    }

    private void Assigned() => _assigned.Text = L("Домашний стадион  •  ", "Home stadium  •  ") +
        (_library.For(_teams[_team.Selected])?.Name ?? L("Стандартный", "Standard"));

    private void Assign(bool use)
    {
        if (use && (_dirty || _files.Selected < 0)) Save();
        _library.Assign(_teams[_team.Selected], use ? _draft.Id : null);
        Assigned();
        Message(_assigned.Text);
    }

    private StadiumFile CurrentDesign()
    {
        StadiumWeather? weather = _preset.ButtonPressed ? new StadiumWeather((FieldSurface)_surface.Selected,
            (int)_weather[0].Value, (int)_weather[1].Value, (int)_weather[2].Value, (int)_weather[3].Value) : null;
        return _draft with { Name = _name.Text.Trim(), Music = _tracks[_track.Selected], Weather = weather };
    }

    private void Save()
    {
        var file = CurrentDesign();
        _library.Save(file);
        _draft = file;
        _files.Clear();
        foreach (var design in _library.Designs) _files.AddItem(design.Name);
        SelectFile();
        _name.Text = file.Name;
        _dirty = false;
        Assigned();
        Buttons();
        Message(L("Сохранено в mods/Stadiums", "Saved to mods/Stadiums"));
    }

    private void Confirm(string prompt, Action action)
    {
        _confirmed = action;
        _confirm.DialogText = prompt;
        _confirm.PopupCentered();
    }

    private void Switch(Action action)
    {
        if (_dirty) Confirm(L("Закрыть без сохранения?", "Discard unsaved changes?"), action);
        else action();
    }

    private void Try(Action action)
    {
        try { action(); }
        catch (Exception e) when (StadiumLibrary.FileError(e)) { Message(e.Message); }
    }

    private void Message(string text) => _status.TooltipText = _status.Text = text;

    private void Buttons()
    {
        _back.Disabled = _undo.Count == 0;
        _forward.Disabled = _redo.Count == 0;
        _save.Text = L("Сохранить", "Save") + (_dirty ? " *" : "");
    }

    private void Edit()
    {
        if (_filling) return;
        StopScene();
        StopSound();
        SyncSound();
        _play.ButtonPressed = false;
        StopCrowd();
        _dirty = _pending = true;
        Message("");
        Buttons();
    }

    private void Snapshot()
    {
        if (_undo.Count >= 16) _undo.RemoveAt(0);
        _undo.Add(_draft.Copy());
        _redo.Clear();
    }

    private void Restore(List<StadiumFile> from, List<StadiumFile> to)
    {
        to.Add(_draft);
        _draft = from[^1];
        from.RemoveAt(from.Count - 1);
        _pattern.Selected = _draft.Pattern;
        RefreshObjects();
        Swatch();
        Edit();
    }

    private Color NesColour(byte ink)
    {
        if (ink == 0 || KunioSession.Palette is not { } colours) return EditorTheme.Field;
        int offset = 3 * (ink - 1);
        return Color.Color8(colours[offset], colours[offset + 1], colours[offset + 2]);
    }

    private void Swatch()
    {
        byte ink = _role.Selected == 0 ? _canvas.Ink : _draft.Colours[_role.Selected - 1];
        _tileInk.Color = _swatch.Color = NesColour(ink);
        _swatch.TooltipText = ink == 0 ? L("Исходный", "Original") : "$" + (ink - 1).ToString("X2");
    }

    private void Colour(byte ink)
    {
        if (_role.Selected == 0)
        {
            _canvas.Ink = ink == 0 ? (byte)0x31 : ink;
            if (_tool.Selected == 1) _tool.Selected = _canvas.Tool = 0;
        }
        else
        {
            Snapshot();
            _draft.Colours[_role.Selected - 1] = ink;
            Edit();
        }
        Swatch();
    }

    public override void _Process(double delta)
    {
        if (_clipWindow?.Visible == true && _pixelSource == PixelSource.Commentator) { TickAnimation(delta); return; }
        if (!IsVisibleInTree()) return;
        if (_timeWindow?.Visible == true) { TickTime(delta); return; }
        if (_browser?.Visible == true) { TickBrowser(delta); return; }
        if (_sceneSkin != null) TickScene(delta);
        if (_clipWindow?.Visible == true) TickAnimation(delta);
        if (_presetWindow?.Visible == true) AdvancePreset(delta);
        if (_fanPlay.ButtonPressed && SelectedObject?.Crowd is { } crowd)
        {
            long previous = (long)_fanTime;
            _fanTime += delta;
            _pending |= PlayCrowd(crowd) || (long)_fanTime != previous;
        }
        if (_play.ButtonPressed)
        {
            long previous = (long)_elapsed;
            _elapsed += delta;
            _pending |= PlayDecorations() || (long)_elapsed != previous;
        }
        if (!_pending) return;
        _pending = false;
        try { RenderPreview(); }
        catch (InvalidOperationException e) { Message(e.Message); }
    }

    // Called only by TeamEditorSmoke with an isolated mods directory.
    internal void Smoke()
    {
        void Capture(string name, int width)
        {
            if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is not { } dir) return;
            Directory.CreateDirectory(dir);
            using var image = Image.CreateFromData(width, _pixels.Length / width, false, Image.Format.Rgb8, _rgb);
            if (image.SavePng(Path.Combine(dir, name + ".png")) != Error.Ok) throw new IOException(name);
        }

        _name.Text = "Stadium test";
        _preset.ButtonPressed = true;
        _weather[1].Value = 3;
        _surface.Selected = (int)FieldSurface.Grass;
        _draft = _draft with { Pattern = 2 };
        _role.Selected = 1 + StadiumSkin.Shade;
        Colour(0x1B);
        RenderPreview();
        _canvas.BeginStroke();
        _canvas.PaintRect(new(490, 8), new(533, 12));
        _canvas.Changed();
        Restore(_undo, _redo);
        if (Paint[8 * 1024 + 490] != 0) throw new InvalidOperationException("Stadium undo");
        Restore(_redo, _undo);
        RenderPreview();
        ObjectMode(true);
        AddObject(StadiumObjectKind.Emblem);
        var badge = SelectedObject!;
        RenderPreview();
        _canvas.SmokeDrag(new(badge.X + 8, badge.Y + 8), new(10, -6));
        if (SelectedObject?.X != badge.X + 10) throw new InvalidOperationException("Object drag");
        Restore(_undo, _redo);
        if (SelectedObject != badge) throw new InvalidOperationException("Drag undo");
        _canvas.SmokeDrag(new(badge.X + 56, badge.Y + 56), new(-8, -8));
        if (SelectedObject?.Width != 48) throw new InvalidOperationException("Object resize");
        Replace(SelectedObject! with { X = 488, Y = 168, Team = "classic/brazil" });
        RenderPreview();
        Capture("stadium-field", 1024);
        _layer.Selected = 1;
        LayerChanged();
        SmokeTiles();
        _role.Selected = 1 + StadiumSkin.Banner;
        Colour(0x15);
        _role.Selected = 1 + StadiumSkin.Fans;
        Colour(0x29);
        RenderPreview();
        _canvas.PaintRect(new(288, 32), new(310, 50));
        _canvas.Ink = 0x26;
        _canvas.PaintRect(new(12, 146), new(100, 148));
        byte[] png = ExportPaint();
        Array.Clear(Paint);
        ImportPaint(png);
        AddObject(StadiumObjectKind.Fans);
        Replace(SelectedObject! with { X = 0, Y = 0, Width = 288, Height = 144, Primary = 0x17, Secondary = 0x29 });
        SmokeCrowd();
        AddObject(StadiumObjectKind.Banner);
        Replace(SelectedObject! with { X = 0, Text = "ВПЕРЁД!" });
        DuplicateObject();
        Reorder(-1);
        RemoveObject();
        DuplicateObject();
        Replace(SelectedObject! with { X = 256, Y = 144, Text = "БРАЗИЛИЯ" });
        AddObject(StadiumObjectKind.Flag);
        Replace(SelectedObject! with { X = 50, Y = 56, Team = "classic/brazil", Primary = 0x29, Secondary = 0x2B });
        DuplicateObject();
        Replace(SelectedObject! with { X = 224, Y = 56 });
        RenderPreview();
        SmokePicture();
        SmokeSlides();
        SmokeCloth();
        RenderPreview();
        Capture("stadium-stands", 512);
        Assign(true);
        var library = new StadiumLibrary(TeamEditorView.ModsDir);
        var file = library.For("classic/brazil") ?? throw new InvalidOperationException("Stadium missing");
        byte[] before = _pixels.ToArray();
        Open(file.Copy());
        RenderPreview();
        if (file.Objects.Length != 8 || file.Objects[2].Cloth?.Amplitude != 3 || file.Objects[4].Cloth == null ||
            file.Objects[1].Crowd?.Reactions[1][0].Paint?.Pixels.Span[0] != 0x27 || file.Objects[6].Picture is not { Width: 16, Height: 12 } ||
            file.Objects[7] is not { X: 480, Width: 24, Height: 18 } || !before.SequenceEqual(_pixels) || file.Objects[0].Width != 48 ||
            file.Objects[2].Text != "ВПЕРЁД!" || file.Objects[5].X != 224)
            throw new InvalidOperationException("Stadium objects reload");
        SmokeObjectMatch(file);
        GD.Print("KUNIO SMOKE STADIUM BOARDS timing, slide order, undo, gallery, preview loop and half-time switch OK");
        GD.Print("KUNIO SMOKE STADIUM PNG OBJECTS alpha, resize, move, replace, undo, copy and match reload OK");
        GD.Print("KUNIO SMOKE STADIUM OBJECTS emblem, banner, flags, fans, mouse, undo, reorder and reload OK");
        var menu = new Ui.Screens.MatchSettingsScreen(_text, new MatchConfig(), library.Designs.ToArray(), file);
        if (menu.SelectedStadium?.Id != _draft.Id || menu.ToConfig().Wind != 3 || menu.ToConfig().Surface != FieldSurface.Grass ||
            file.Stands[32 * 512 + 288] != 0 || file.Stands[146 * 512 + 12] != 0x26 ||
            file.Field[8 * 1024 + 490] != 0x31 || file.Colours[StadiumSkin.Fans] != 0x29)
            throw new InvalidOperationException("Stadium settings");
        SmokePresets();
        Capture("stadium-effects", 512);
        SmokeSound();
        Open(file.Copy());
        SmokeGallery();
        SmokeLayersAndAnimation();
        SmokeArchive();
        SmokeBrowser();
        var tabs = GetParent<TabContainer>();
        int previous = tabs.CurrentTab;
        var editor = tabs.GetChildren().OfType<CommentatorEditor>().Single();
        tabs.CurrentTab = tabs.GetTabIdxFromControl(editor);
        editor.Smoke(() =>
        {
            if (!_clipWindow!.Visible || !_frameControls.Visible || _activation.Visible || !_drawing.IsVisibleInTree())
                throw new InvalidOperationException("Portrait controls");
            _drawing.Flood(new(0, 0), 19);
            InsertCel(true);
            _drawing.Flood(new(0, 0), 20);
            _duration.Value = 3;
            ApplyAnimation();
        });
        tabs.CurrentTab = previous;
        GD.Print("KUNIO SMOKE STADIUM pitch, stands, PNG, undo, save, assignment and weather OK");
    }

    internal StadiumPreview PreviewMap(FieldSurface surface)
    {
        if (!_maps.TryGetValue(surface, out var map))
            _maps[surface] = map = new StadiumPreview(KunioSession.Prg!, KunioSession.Chr!, KunioSession.Stadium, surface);
        return map;
    }

    private void RenderPreview()
    {
        var map = PreviewMap((FieldSurface)_surface.Selected);
        if (_pixels.Length != Paint.Length)
        {
            _pixels = new byte[Paint.Length];
            _rgb = new byte[Paint.Length * 3];
        }
        map.Render(PreviewSkin(), Stands, _pixels);
        new NesPalette(KunioSession.Palette!).ToRgb(_pixels, _rgb);
        using var image = Image.CreateFromData(MapWidth, MapHeight, false, Image.Format.Rgb8, _rgb);
        _canvas.UpdateImage(image, _pixels, Paint);
        if (_canvas.TileMode) _grid.QueueRedraw();
    }
}
