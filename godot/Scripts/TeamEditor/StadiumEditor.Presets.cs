using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Game.Content.Packs;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private StadiumObjectLibrary? _presetLibrary;
    private StadiumObjectLibrary Presets => _presetLibrary ??= new StadiumObjectLibrary(TeamEditorView.ModsDir);
    private Window? _presetWindow;
    private Button _storeObject = null!, _placeObject = null!, _deletePreset = null!;
    private ItemList _presetList = null!;
    private LineEdit _presetFilter = null!;
    private Label _presetInfo = null!;
    private TextureRect _presetPicture = null!;
    private readonly List<StadiumPreset> _matches = new();
    private StadiumPreset? _chosen;
    private Button _renamePreset = null!, _exportPreset = null!, _prevPresets = null!, _nextPresets = null!;
    private OptionButton _category = null!, _presetEvent = null!;
    private CheckButton _mine = null!;
    private CheckBox _pausePresets = null!;
    private Label _presetPageLabel = null!;
    private readonly List<PresetPreview> _thumbs = new();
    private PresetPreview? _sample;
    private const int PageSize = 6;
    private int _presetPage;
    private double _sampleTime;
    private enum Section { All, Flags, Fans, Banners, Boards, Decorations, Animations, Groups }

    private StadiumPreset[]? _examples;
    private StadiumPreset[] BuiltIns() => _examples ??= CreateExamples().ToArray();

    private IEnumerable<StadiumPreset> CreateExamples()
    {
        StadiumPreset Entry(string ru, string en, StadiumObject item) => new(Guid.Empty, L(ru, en), item);
        StadiumPreset Animation(string ru, string en, int x, int y, StadiumAnimation clip) =>
            Entry(ru, en, new StadiumObject(StadiumObjectKind.Animation, true, x, y, clip.Width, clip.Height, 1, 1)
                { Name = L(ru, en), Animation = clip });
        yield return Animation("Фотограф", "Photographer", 32, 198, StadiumAnimationExamples.Photographer());
        yield return Animation("Оператор", "Camera operator", 80, 198, StadiumAnimationExamples.Operator());
        yield return Animation("Талисман", "Mascot", 134, 190, StadiumAnimationExamples.Mascot());
        yield return Animation("Бегущая реклама", "Moving ad", 180, 203, StadiumAnimationExamples.Sign());
        const StadiumObjectKind drum = StadiumObjectKind.Drum, smoke = StadiumObjectKind.Smoke, confetti = StadiumObjectKind.Confetti;
        yield return Entry("Барабан • синий", "Blue drum", new(drum, true, 92, 98, 44, 44, 0x13, 0x2A) { Effect = new() });
        yield return Entry("Барабан • красный", "Red drum", new(drum, true, 166, 98, 44, 44, 0x17, 0x29) { Effect = new(1, 7) });
        yield return Entry("Дым • голубой", "Blue smoke", new(smoke, true, 18, 30, 72, 112, 0x22, 0x32) { Effect = new() });
        yield return Entry("Дым • красный после гола", "Red goal smoke", new(smoke, true, 193, 26, 76, 116, 0x17, 0x27)
            { Effect = new(-1, 7, 8, true) });
        yield return Entry("Конфетти • золото", "Golden confetti", new(confetti, true, 0, 0, 288, 144, 0x29, 0x38)
            { Effect = new(-1, 5, 9) });
        yield return Entry("Конфетти • хозяева", "Home confetti", new(confetti, true, 0, 0, 144, 144, 0x22, 0x32)
            { Effect = new(0, 5, 7) });
        yield return Entry("Конфетти • гости", "Away confetti", new(confetti, true, 144, 0, 144, 144, 0x17, 0x27)
            { Effect = new(1, 5, 7) });
        yield return Entry("Трибуна • волна", "Crowd wave", new(StadiumObjectKind.Fans, true, 0, 0, 144, 140, 0x13, 0x31)
            { Crowd = StadiumCrowd.Default() });
        yield return Entry("Трибуна • гости", "Visiting fans", new(StadiumObjectKind.Fans, true, 144, 0, 144, 140, 0x17, 0x31)
            { Crowd = StadiumCrowd.Default() with { Side = 1, Wave = false } });
        yield return Entry("Флаг • полосы", "Striped flag", new(StadiumObjectKind.Flag, true, 42, 48, 72, 80, 0x13, 0x31)
            { Cloth = new StadiumCloth(8, 3) });
        yield return Entry("Щит • два слайда", "Board • two slides", new(StadiumObjectKind.Banner, true, 16, 150, 232, 32, 0x13, 0x31)
            { Slides = [new StadiumSlide(L("ВПЕРЁД!", "GO TEAM!")), new StadiumSlide(L("МЫ С ВАМИ", "TOGETHER"))] });
        yield return Entry("Растяжка • вперёд", "Go team banner", new(StadiumObjectKind.Banner, true, 0, 144, 256, 48, 0x13, 0x31,
            Text: L("ВПЕРЁД!", "GO TEAM!")) { Cloth = new StadiumCloth(4, 4) });
        yield return new StadiumPreset(Guid.Empty, L("Сектор • синие", "Blue supporters"),
            new StadiumObject(StadiumObjectKind.Fans, true, 0, 0, 144, 140, 0x13, 0x31)
                { Crowd = StadiumCrowd.Default() })
        {
            Extra =
            [
                new(StadiumObjectKind.Flag, true, 12, 35, 54, 72, 0x13, 0x31)
                {
                    Cloth = new(6, 3),
                    Timeline = new(360, [new(ClipTrigger.Always, 0, 360, []),
                        new(ClipTrigger.HomeGoal, 0, 120, [new(18, 8, -24), new(48, 0, -8), new(68, 8, -24), new(119, 0, 0)])])
                },
                new(drum, true, 84, 94, 40, 42, 0x13, 0x2A) { Effect = new(0, 6) },
                new(StadiumObjectKind.Banner, true, 0, 142, 144, 28, 0x13, 0x31, Text: L("ВПЕРЁД!", "GO TEAM!"))
                {
                    Cloth = new(3, 5),
                    Timeline = new(360, [new(ClipTrigger.Always, 0, 360, []),
                        new(ClipTrigger.HomeGoal, 12, 108, [new(20, 0, -24), new(80, 0, -24), new(107, 0, 0)])])
                }
            ]
        };
    }

    private StadiumObject[] SelectedLayers()
    {
        if (SelectedObject == null) return [];
        var indices = PickedLayers().Append(_selectedObject)
            .SelectMany(i => StadiumLayers.Members(_draft.Objects, i)).Distinct().OrderBy(i => i);
        return indices.Select(i => _draft.Objects[i]).ToArray();
    }

    private void BuildPresetButtons()
    {
        var row = Row(_objects);
        AddButton(row, L("Библиотека объектов", "Object library"), () => OpenPresets());
        var save = new ConfirmationDialog { Title = L("Сохранить в библиотеку", "Save to library") };
        var name = new LineEdit { MaxLength = 60, CustomMinimumSize = new Vector2(320, 0),
            PlaceholderText = L("Название объекта или группы", "Object or group name") };
        save.AddChild(name);
        AddChild(save);
        _storeObject = AddButton(row, L("Сохранить как…", "Save as…"), () =>
        {
            name.Text = SelectedObject?.Group ?? SelectedObject?.Name ?? "";
            save.PopupCentered();
            name.GrabFocus();
            name.SelectAll();
        });
        _storeObject.TooltipText = L("Сохранить выбранные слои вместе с их группами", "Save selected layers including their groups");
        save.Confirmed += () => Try(() =>
        {
            if (SelectedObject != null)
                OpenPresets(Presets.AddLayers(name.Text, SelectedLayers(), StadiumChoice.Emblem));
        });
    }

    private void BuildPresets()
    {
        var win = _presetWindow = new Window { Title = L("Библиотека объектов и анимаций", "Object and animation library"),
            Theme = EditorTheme.Build(), Transient = true, Exclusive = true, Visible = false, MinSize = new Vector2I(740, 466) };
        AddChild(win);
        win.CloseRequested += win.Hide;
        win.WindowInput += e => { if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) win.Hide(); };
        win.VisibilityChanged += () =>
        {
            if (win.Visible) return;
            _thumbs.Clear();
            _sample = null;
            _presetPicture.Texture = null;
            _presetList.Clear();
        };
        var panel = new ColorRect { Color = EditorTheme.Background };
        win.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var body = new VBoxContainer();
        panel.AddChild(body);
        body.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 14);
        _presetFilter = new LineEdit { PlaceholderText = L("Название, слой или текст", "Name, layer or text"),
            ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _mine = new CheckButton { Text = L("Мои", "Mine") };
        _category = Choice();
        Options(_category, _ => ListPresets(), L("Все категории", "All categories"), L("Флаги", "Flags"),
            L("Болельщики", "Fans"), L("Баннеры", "Banners"), L("Рекламные щиты", "Ad boards"),
            L("Декорации", "Decorations"), L("Анимации", "Animations"), L("Группы", "Groups"));
        var top = Row(body, _presetFilter, _category, _mine);
        BuildExchange(win, top);
        _mine.Toggled += _ => ListPresets();

        var split = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        split.AddThemeConstantOverride("separation", 14);
        body.AddChild(split);
        var shelf = new VBoxContainer { CustomMinimumSize = new Vector2(358, 0) };
        split.AddChild(shelf);
        _presetList = new ItemList
        {
            IconMode = ItemList.IconModeEnum.Top, MaxColumns = 2, FixedColumnWidth = 160,
            FixedIconSize = new Vector2I(148, 58), MaxTextLines = 1,
            SizeFlagsVertical = SizeFlags.ExpandFill, TextureFilter = TextureFilterEnum.Nearest
        };
        _presetList.AddThemeConstantOverride("v_separation", 8);
        shelf.AddChild(_presetList);
        var nav = Row(shelf);
        _prevPresets = AddButton(nav, "‹", () => ShowPage(_presetPage - 1));
        _presetPageLabel = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Center };
        nav.AddChild(_presetPageLabel);
        _nextPresets = AddButton(nav, "›", () => ShowPage(_presetPage + 1));
        var detail = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        split.AddChild(detail);
        _presetPicture = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.Nearest,
            SizeFlagsVertical = SizeFlags.ExpandFill };
        detail.AddChild(_presetPicture);
        _pausePresets = new CheckBox { Text = L("Пауза", "Pause") };
        _presetEvent = Choice();
        _presetEvent.AddItem(L("Автопоказ", "Auto preview"));
        SceneOptions(_presetEvent, () => { _sampleTime = 0; AdvancePreset(0); });
        Row(detail, _presetEvent, _pausePresets);
        _presetInfo = new Label { ClipText = true };
        body.AddChild(_presetInfo);
        var buttons = Row(body);
        _placeObject = AddButton(buttons, L("Разместить", "Place"), InsertPreset);
        var rename = new ConfirmationDialog { Title = L("Переименовать шаблон", "Rename template") };
        var newName = new LineEdit { MaxLength = 60, CustomMinimumSize = new Vector2(310, 0) };
        rename.AddChild(newName);
        win.AddChild(rename);
        _renamePreset = AddButton(buttons, L("Переименовать…", "Rename…"), () =>
        {
            if (_chosen == null) return;
            newName.Text = _chosen.Name;
            rename.PopupCentered();
            newName.GrabFocus();
            newName.SelectAll();
        });
        rename.Confirmed += () => PresetAction(() =>
        {
            if (_chosen == null) return;
            Presets.Rename(_chosen.Id, newName.Text);
            ResetFilters(_chosen.Id);
        });
        var remove = new ConfirmationDialog { Title = L("Удалить из библиотеки", "Remove from library") };
        win.AddChild(remove);
        _deletePreset = AddButton(buttons, L("Удалить…", "Delete…"), () =>
        {
            if (_chosen == null) return;
            remove.DialogText = L($"Удалить «{_chosen.Name}»? Копии на стадионах сохранятся.",
                $"Remove “{_chosen.Name}”? Placed copies will stay.");
            remove.PopupCentered();
        });
        remove.Confirmed += () => PresetAction(() =>
        {
            if (_chosen == null) return;
            Presets.Remove(_chosen.Id);
            ListPresets();
        });
        buttons.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        AddButton(buttons, L("Закрыть", "Close"), win.Hide);
        _presetFilter.TextChanged += _ => ListPresets();
        _presetList.ItemSelected += i => PickPreset(_presetPage * PageSize + (int)i);
        _presetList.ItemActivated += i => { PickPreset(_presetPage * PageSize + (int)i); InsertPreset(); };
    }

    private void PresetAction(Action action)
    {
        try { action(); }
        catch (Exception e) when (StadiumLibrary.FileError(e)) { PresetMessage(e.Message); }
    }

    private void PresetMessage(string text) => _presetInfo.TooltipText = _presetInfo.Text = text;

    private void BuildExchange(Window window, Control bar)
    {
        foreach (bool export in new[] { false, true })
        {
            string title = export ? L("Экспорт…", "Export…") : L("Импорт…", "Import…");
            var dialog = new FileDialog { Title = title, Access = FileDialog.AccessEnum.Filesystem,
                Filters = ["*.object.json ; Stadium object"],
                FileMode = export ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile };
            window.AddChild(dialog);
            dialog.FileSelected += path => PresetAction(() =>
            {
                if (!export) { ResetFilters(Presets.Import(path)); return; }
                if (_chosen == null) return;
                if (!path.EndsWith(".object.json", StringComparison.OrdinalIgnoreCase))
                    throw new System.IO.InvalidDataException(L("Выберите файл .object.json", "Choose an .object.json file"));
                Presets.Export(path, _chosen, StadiumChoice.Emblem);
                PresetMessage(L("Экспортировано: ", "Exported: ") + path);
            });
            var button = AddButton(bar, title, () =>
            {
                if (export && _chosen != null)
                    dialog.CurrentFile = string.Concat(_chosen.Name.Split(System.IO.Path.GetInvalidFileNameChars())) + ".object.json";
                dialog.PopupCenteredRatio(0.8f);
            });
            if (export) _exportPreset = button;
        }
    }

    private void OpenPresets(Guid? select = null)
    {
        if (_presetWindow == null) BuildPresets();
        _presetEvent.Selected = 0;
        _pausePresets.ButtonPressed = false;
        ResetFilters(select);
        if (Presets.Errors.Count != 0) PresetMessage(Presets.Errors[0]);
        _presetWindow!.PopupCenteredClamped(new Vector2I(940, 570), 0.96f);
        _presetFilter.GrabFocus();
    }

    private void ResetFilters(Guid? select)
    {
        _presetFilter.Text = "";
        _category.Selected = 0;
        _mine.SetPressedNoSignal(false);
        ListPresets(select);
    }

    private static bool InSection(StadiumPreset p, Section section) => section switch
    {
        Section.All => true,
        Section.Groups => p.Count > 1,
        _ => p.Layers().Any(o => section switch
        {
            Section.Flags => o.Kind == StadiumObjectKind.Flag,
            Section.Fans => o.Kind == StadiumObjectKind.Fans,
            Section.Banners => o.Kind == StadiumObjectKind.Banner && o.Slides == null,
            Section.Boards => o.Slides != null,
            Section.Animations => o.Animation != null,
            _ => o.Kind is StadiumObjectKind.Emblem or StadiumObjectKind.Picture || o.Effect != null
        })
    };

    private void ListPresets(Guid? select = null)
    {
        _matches.Clear();
        string query = _presetFilter.Text.Trim();
        bool Match(string? s) => s?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;
        foreach (var p in Presets.Entries.Concat(BuiltIns()))
        {
            if (_mine.ButtonPressed && p.Id == Guid.Empty || !InSection(p, (Section)_category.Selected)) continue;
            if (Match(p.Name) || p.Layers().Any(o => Match(o.Name) || Match(o.Text) || o.Slides?.Any(s => Match(s.Text)) == true))
                _matches.Add(p);
        }
        int index = Math.Max(0, _matches.FindIndex(p => p.Id == select));
        ShowPage(index / PageSize, index);
    }

    private void ShowPage(int page, int? select = null)
    {
        _presetPage = page;
        _thumbs.Clear();
        _presetList.Clear();
        foreach (var p in _matches.Skip(page * PageSize).Take(PageSize))
        {
            var tile = new PresetPreview(p, 148, 58);
            _thumbs.Add(tile);
            int i = _presetList.AddItem((p.Id == Guid.Empty ? "" : "★ ") + p.Name, tile.Texture);
            _presetList.SetItemTooltip(i, p.Name);
        }
        int pages = (_matches.Count + PageSize - 1) / PageSize;
        _presetPageLabel.Text = _matches.Count == 0 ? L("Нет совпадений", "No matches") :
            L($"Стр. {page + 1} / {pages}    ·    Всего {_matches.Count}", $"Page {page + 1} / {pages}    ·    {_matches.Count} items");
        _prevPresets.Disabled = page == 0;
        _nextPresets.Disabled = page + 1 >= pages;
        PickPreset(select ?? page * PageSize);
    }

    private void PickPreset(int index)
    {
        if (index / PageSize != _presetPage) { ShowPage(index / PageSize, index); return; }
        _chosen = _matches.ElementAtOrDefault(index);
        _deletePreset.Disabled = _renamePreset.Disabled = _chosen == null || _chosen.Id == Guid.Empty;
        _exportPreset.Disabled = _chosen == null;
        _placeObject.Disabled = _chosen == null || _draft.Objects.Length + _chosen.Count > StadiumFile.MaxObjects;
        _sample = null;
        _presetPicture.Texture = null;
        if (_chosen == null) { PresetMessage(L("Ничего не найдено", "No matches")); return; }
        _presetList.Select(index % PageSize);
        _presetList.EnsureCurrentIsVisible();
        _sample = new PresetPreview(_chosen, 420, 238);
        _presetPicture.Texture = _sample.Texture;
        _sampleTime = 0.5;
        int n = _chosen.Count;
        string details = L($"Слоёв: {n}", $"Layers: {n}") + "   ·   " +
            (_placeObject.Disabled ? L("Не хватает свободных слоёв", "Not enough free layers") :
                Stands ? L("На трибуны", "To stands") : L("На поле", "To pitch"));
        PresetMessage($"{_chosen.Name}   ·   {_sample.Width} × {_sample.Height}   ·   {details}");
        AdvancePreset(0);
    }

    private void AdvancePreset(double delta)
    {
        if (_sample == null || (delta > 0 && _pausePresets.ButtonPressed)) return;
        long before = (long)(_sampleTime * 20);
        _sampleTime += delta;
        if (delta > 0 && before == (long)(_sampleTime * 20)) return;
        ClipTrigger? trigger = _presetEvent.Selected <= 0 ? null : SceneTrigger(_presetEvent.Selected - 1);
        long tick = (long)(_sampleTime * 60);
        bool force = delta == 0 || before / 20 != tick / 60;
        _sample.Draw(tick, trigger, force);
        if (force || before / 2 != tick / 6)
            foreach (var thumb in _thumbs) thumb.Draw(tick, trigger, force);
    }

    // Only the current page and selected detail own live skins. Sample at display resolution.
    private sealed class PresetPreview
    {
        private readonly StadiumSkin _skin;
        private readonly StadiumObject _focus;
        private readonly int _w, _h, _drawW, _drawH;
        private readonly ClipTrigger? _autoEvent;
        public int Width { get; }
        public int Height { get; }
        public byte[] Rgb { get; }
        public ImageTexture Texture { get; }

        public PresetPreview(StadiumPreset p, int w, int h)
        {
            // Include the complete path so the moving object never leaves its thumbnail.
            int left = p.Layers().Min(o => o.X), top = p.Layers().Min(o => o.Y);
            int right = p.Layers().Max(o => o.X + o.Width), bottom = p.Layers().Max(o => o.Y + o.Height);
            foreach (var o in p.Layers())
            {
                if (o.Timeline == null) continue;
                foreach (var segment in o.Timeline.Segments)
                {
                    if (segment.Trigger != ClipTrigger.Always) _autoEvent ??= segment.Trigger;
                    foreach (var key in segment.Keys)
                    {
                        int x = Math.Clamp(o.X + key.X, 0, StadiumFile.PitchWidth - o.Width);
                        int y = Math.Clamp(o.Y + key.Y, 0, StadiumFile.PitchHeight - o.Height);
                        left = Math.Min(left, x);
                        top = Math.Min(top, y);
                        right = Math.Max(right, x + o.Width);
                        bottom = Math.Max(bottom, y + o.Height);
                    }
                }
            }
            var items = p.Layers().Select(o => o with { X = o.X - left, Y = o.Y - top, Stands = false, Hidden = false }).ToArray();
            _skin = StadiumChoice.Skin(new StadiumFile { Objects = items })!;
            _focus = items.FirstOrDefault(o => o.Animation is { Trigger: not ClipTrigger.Always }) ??
                items.FirstOrDefault(o => o.Effect != null) ?? items.FirstOrDefault(o => o.Crowd != null) ?? items[0];
            Width = right - left;
            Height = bottom - top;
            _w = w;
            _h = h;
            _drawW = Math.Clamp(h * Width / Height, 1, w);
            _drawH = Math.Clamp(w * Height / Width, 1, h);
            Rgb = new byte[w * h * 3];
            using var image = Image.CreateFromData(w, h, false, Image.Format.Rgb8, Rgb);
            Texture = ImageTexture.CreateFromImage(image);
        }

        public void Draw(long tick, ClipTrigger? trigger, bool force)
        {
            trigger ??= _autoEvent;
            if (!AnimateExample(_skin, trigger == null ? _focus : null, tick, trigger) && !force) return;
            var palette = KunioSession.Palette!;
            for (int y = 0; y < _drawH; y++)
            for (int x = 0; x < _drawW; x++)
            {
                byte checker = (byte)(((x / 8 + y / 8) & 1) == 0 ? 0x00 : 0x2D);
                byte colour = _skin.FieldPixel((2 * x + 1) * Width / (2 * _drawW),
                    (2 * y + 1) * Height / (2 * _drawH), 0, checker, 0x30, 0, 0);
                int dst = ((y + (_h - _drawH) / 2) * _w + x + (_w - _drawW) / 2) * 3;
                palette.AsSpan(colour * 3, 3).CopyTo(Rgb.AsSpan(dst, 3));
            }
            using var image = Image.CreateFromData(_w, _h, false, Image.Format.Rgb8, Rgb);
            Texture.Update(image);
        }
    }

    private void SmokeCatalogue()
    {
        var old = _draft.Copy();
        var camera = BuiltIns().First(p => p.Item.Animation != null).Item;
        var sign = BuiltIns().First(p => p.Item.Slides != null).Item;
        Open(NewFile() with { Objects = [camera with { Group = "Duo" }, sign with { Group = "Duo" }] });
        ObjectMode(true);
        SelectItem(0);
        var saved = Presets.AddLayers("Duo", SelectedLayers(), StadiumChoice.Emblem);
        OpenPresets(saved);
        if (_chosen?.Count != 2 || _thumbs.Count != PageSize || _nextPresets.Disabled)
            throw new InvalidOperationException("Incomplete group or page");
        _nextPresets.EmitSignal(Button.SignalName.Pressed);
        if (_presetPage != 1 || _prevPresets.Disabled) throw new InvalidOperationException("Page navigation");
        foreach (Section category in Enum.GetValues<Section>())
            if (!BuiltIns().Any(p => InSection(p, category))) throw new InvalidOperationException("Empty category " + category);
        _category.Selected = (int)Section.Boards;
        ListPresets();
        if (_matches.Count != 2) throw new InvalidOperationException("Board category");
        _mine.ButtonPressed = true;
        if (_matches.Count != 1 || _chosen?.Id != saved) throw new InvalidOperationException("Mine filter");
        string path = System.IO.Path.Combine(TeamEditorView.ModsDir, "duo.object.json");
        Presets.Export(path, _chosen, StadiumChoice.Emblem);
        var imported = Presets.Import(path);
        Presets.Remove(saved);
        Open(NewFile());
        ResetFilters(imported);
        if (_chosen?.Name != "Duo (2)" || _sample == null) throw new InvalidOperationException("Import selection");
        var still = _thumbs[0].Rgb.ToArray();
        _pausePresets.ButtonPressed = true;
        AdvancePreset(2.1);
        if (!still.SequenceEqual(_thumbs[0].Rgb)) throw new InvalidOperationException("Pause thumbnails");
        _pausePresets.ButtonPressed = false;
        AdvancePreset(2.1);
        if (still.SequenceEqual(_thumbs[0].Rgb)) throw new InvalidOperationException("Frozen thumbnail");
        InsertPreset();
        Presets.Remove(imported);
        if (Members.Length != 2 || _draft.Objects[0].Animation == null || _draft.Objects[1].Slides?.Length != 2)
            throw new InvalidOperationException("Group placement");
        Restore(_undo, _redo);
        if (_draft.Objects.Length != 0) throw new InvalidOperationException("Group undo");
        _scenePlay.ButtonPressed = false;
        var section = BuiltIns().Single(p => p.Count > 1);
        Open(NewFile() with { Objects = Enumerable.Repeat(sign, StadiumFile.MaxObjects - 1).ToArray() });
        PlacePreset(section);
        if (_draft.Objects.Length != StadiumFile.MaxObjects - 1 || _undo.Count != 0)
            throw new InvalidOperationException("Partial placement at object limit");
        Open(old);
        GD.Print("KUNIO SMOKE OBJECT CATALOGUE live thumbnails, pause, categories, export, import, group transfer and undo OK");
    }

    private void SmokePresets()
    {
        SmokeCatalogue();
        ObjectMode(true);
        OpenPresets();
        foreach (var preset in BuiltIns())
        {
            if (_matches.All(p => p.Name != preset.Name)) throw new InvalidOperationException("Missing preset");
            PickPreset(_matches.FindIndex(p => p.Name == preset.Name));
            if (_sample == null) throw new InvalidOperationException("Missing preset preview");
        }
        PickPreset(_matches.FindIndex(p => p.Item.Kind == StadiumObjectKind.Drum));
        var still = _sample!.Rgb.ToArray();
        AdvancePreset(0.1);
        if (still.SequenceEqual(_sample!.Rgb) || !_deletePreset.Disabled) throw new InvalidOperationException("Drum preview");
        InsertPreset();
        var id = Presets.Add("Smoke test drum", SelectedObject!);
        OpenPresets(id);
        _presetFilter.Text = "test drum";
        ListPresets();
        if (_chosen?.Id != id || _matches.Count != 1 || _deletePreset.Disabled)
            throw new InvalidOperationException("Object library filter");
        InsertPreset();
        Presets.Remove(id);
        _effectSpeed.Value = 8;
        if (SelectedObject?.Effect?.Speed != 8 || _draft.Objects[^2].Effect?.Speed != 5)
            throw new InvalidOperationException("Preset independence");
        Restore(_undo, _redo);
        Restore(_undo, _redo);
        AddObject(StadiumObjectKind.Smoke);
        _goalOnly.ButtonPressed = true;
        _density.Value = 8;
        _effectSide.Selected = 2;
        ChangeEffect();
        if (SelectedObject?.Effect != new StadiumEffect(1, 5, 8, true)) throw new InvalidOperationException("Goal smoke");
        AddObject(StadiumObjectKind.Confetti);
        _effectSide.Selected = 2;
        ChangeEffect();
        if (!Stands || !_play.ButtonPressed || _draft.Objects.Length != 11)
            throw new InvalidOperationException("Effect insertion");
        _elapsed = 2.2;
        RenderPreview();
        var before = _pixels.ToArray();
        _elapsed = 0.6;
        RenderPreview();
        if (before.SequenceEqual(_pixels) || _pixels.Count(p => p == 0x37) < 40)
            throw new InvalidOperationException("Effect preview");
        GD.Print("KUNIO SMOKE EFFECTS library, preview, filter, copies, undo, drum, smoke and goal confetti OK");
    }

    private void InsertPreset()
    {
        if (_chosen == null || _placeObject.Disabled) return;
        PlacePreset(_chosen);
        _presetWindow!.Hide();
    }

    private void PlacePreset(StadiumPreset preset)
    {
        if (_draft.Objects.Length + preset.Count > StadiumFile.MaxObjects) return;
        var items = preset.PlaceAll(Stands, FreeGroup());
        Snapshot();
        _selectedObject = _draft.Objects.Length;
        _draft = _draft with { Objects = [.. _draft.Objects, .. items] };
        RefreshObjects();
        Edit();
        if (items.Length > 1) _scenePlay.ButtonPressed = true;
        else
        {
            var item = items[0];
            if (item.Crowd?.Enabled == true) _fanPlay.ButtonPressed = true;
            if (item.Animation != null || item.Effect != null || item.Cloth != null || item.Slides?.Length > 1) _play.ButtonPressed = true;
        }
    }
}
