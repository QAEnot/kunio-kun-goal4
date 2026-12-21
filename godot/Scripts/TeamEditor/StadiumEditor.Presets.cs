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
    private StadiumSkin? _sample;
    private ImageTexture? _sampleTexture;
    private byte[] _sampleRgb = Array.Empty<byte>();
    private double _sampleTime;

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
        yield return Entry("Растяжка • вперёд", "Go team banner", new(StadiumObjectKind.Banner, true, 0, 144, 256, 48, 0x13, 0x31,
            Text: L("ВПЕРЁД!", "GO TEAM!")) { Cloth = new StadiumCloth(4, 4) });
    }

    private void BuildPresetButtons()
    {
        var row = Row(_objects);
        AddButton(row, L("Библиотека объектов", "Object library"), () => OpenPresets());
        var save = new ConfirmationDialog { Title = L("Сохранить объект в библиотеку", "Save object to library") };
        var name = new LineEdit { MaxLength = 60, CustomMinimumSize = new Vector2(320, 0),
            PlaceholderText = L("Название объекта", "Object name") };
        save.AddChild(name);
        AddChild(save);
        _storeObject = AddButton(row, L("Сохранить как…", "Save as…"), () =>
        {
            name.Text = "";
            save.PopupCentered();
            name.GrabFocus();
        });
        save.Confirmed += () => Try(() =>
        {
            if (SelectedObject is { } item) OpenPresets(Presets.Add(name.Text, item));
        });
    }

    private void BuildPresets()
    {
        var win = _presetWindow = new Window { Title = L("Библиотека объектов", "Object library"),
            Theme = EditorTheme.Build(), Transient = true, Exclusive = true, Visible = false, MinSize = new Vector2I(620, 360) };
        AddChild(win);
        win.CloseRequested += win.Hide;
        win.WindowInput += e => { if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) win.Hide(); };
        var panel = new ColorRect { Color = EditorTheme.Panel };
        win.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var body = new VBoxContainer();
        panel.AddChild(body);
        body.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 14);
        _presetFilter = new LineEdit { PlaceholderText = L("Найти объект", "Find object"), ClearButtonEnabled = true };
        body.AddChild(_presetFilter);
        var split = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddChild(split);
        _presetList = new ItemList { CustomMinimumSize = new Vector2(290, 0) };
        split.AddChild(_presetList);
        _presetPicture = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.Nearest,
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
        split.AddChild(_presetPicture);
        _presetInfo = new Label { ClipText = true };
        body.AddChild(_presetInfo);
        var buttons = Row(body);
        _placeObject = AddButton(buttons, L("Разместить", "Place"), InsertPreset);
        var remove = new ConfirmationDialog { Title = L("Удалить из библиотеки", "Remove from library") };
        win.AddChild(remove);
        _deletePreset = AddButton(buttons, L("Удалить…", "Delete…"), () =>
        {
            if (_chosen == null) return;
            remove.DialogText = L($"Удалить «{_chosen.Name}»? Копии на стадионах сохранятся.",
                $"Remove “{_chosen.Name}”? Placed copies will stay.");
            remove.PopupCentered();
        });
        remove.Confirmed += () =>
        {
            if (_chosen == null) return;
            try { Presets.Remove(_chosen.Id); ListPresets(); }
            catch (Exception e) when (StadiumLibrary.FileError(e)) { _presetInfo.Text = e.Message; }
        };
        buttons.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        AddButton(buttons, L("Закрыть", "Close"), win.Hide);
        _presetFilter.TextChanged += _ => ListPresets();
        _presetList.ItemSelected += i => PickPreset((int)i);
        _presetList.ItemActivated += i => { PickPreset((int)i); InsertPreset(); };
    }

    private void OpenPresets(Guid? select = null)
    {
        if (_presetWindow == null) BuildPresets();
        _presetFilter.Text = "";
        ListPresets(select);
        if (Presets.Errors.Count != 0) _presetInfo.Text = Presets.Errors[0];
        _presetWindow!.PopupCenteredClamped(new Vector2I(820, 480), 0.96f);
    }

    private void ListPresets(Guid? select = null)
    {
        _matches.Clear();
        _presetList.Clear();
        foreach (var p in Presets.Entries.Concat(BuiltIns()))
        {
            if (!p.Name.Contains(_presetFilter.Text.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
            _matches.Add(p);
            _presetList.AddItem((p.Id == Guid.Empty ? "" : "★ ") + p.Name);
        }
        PickPreset(Math.Max(0, _matches.FindIndex(p => p.Id == select)));
    }

    private void PickPreset(int index)
    {
        _chosen = _matches.ElementAtOrDefault(index);
        _deletePreset.Disabled = _chosen == null || _chosen.Id == Guid.Empty;
        _placeObject.Disabled = _chosen == null || _draft.Objects.Length == StadiumFile.MaxObjects;
        _sample = null;
        _sampleTexture = null;
        _presetPicture.Texture = null;
        _presetInfo.Text = L("Ничего не найдено", "No matches");
        if (_chosen == null) return;
        _presetList.Select(index);
        _presetList.EnsureCurrentIsVisible();
        var item = _chosen.Item with { X = 0, Y = 0, Stands = false, Hidden = false };
        _sample = StadiumChoice.Skin(new StadiumFile { Objects = [item] });
        _sampleTime = 0.5;
        _sampleRgb = new byte[item.Width * item.Height * 3];
        _presetInfo.Text = $"{_chosen.Name}   •   {item.Width} × {item.Height}   •   " +
            (Stands ? L("Трибуны", "Stands") : L("Поле", "Pitch"));
        AdvancePreset(0);
    }

    private void AdvancePreset(double delta)
    {
        if (_sample == null || _chosen == null) return;
        long before = (long)(_sampleTime * 20);
        _sampleTime += delta;
        if (delta > 0 && before == (long)(_sampleTime * 20)) return;
        var item = _chosen.Item;
        if (!AnimateExample(_sample, item, (long)(_sampleTime * 60)) && delta > 0 && (long)_sampleTime == before / 20) return;
        int w = item.Width, h = item.Height;
        var palette = KunioSession.Palette!;
        for (int i = 0; i < w * h; i++)
        {
            int x = i % w, y = i / w;
            byte checker = (byte)(((x / 8 + y / 8) & 1) == 0 ? 0x00 : 0x2D);
            byte colour = _sample.FieldPixel(x, y, 0, checker, 0x30, 0, 0);
            Array.Copy(palette, colour * 3, _sampleRgb, i * 3, 3);
        }
        using var img = Image.CreateFromData(w, h, false, Image.Format.Rgb8, _sampleRgb);
        if (_sampleTexture == null) _presetPicture.Texture = _sampleTexture = ImageTexture.CreateFromImage(img);
        else _sampleTexture.Update(img);
    }

    private void SmokePresets()
    {
        ObjectMode(true);
        OpenPresets();
        foreach (var preset in BuiltIns())
        {
            if (_matches.All(p => p.Name != preset.Name)) throw new InvalidOperationException("Missing preset");
            PickPreset(_matches.FindIndex(p => p.Name == preset.Name));
            if (_sample == null) throw new InvalidOperationException("Missing preset preview");
        }
        PickPreset(_matches.FindIndex(p => p.Item.Kind == StadiumObjectKind.Drum));
        var still = _sampleRgb.ToArray();
        AdvancePreset(0.1);
        if (still.SequenceEqual(_sampleRgb) || !_deletePreset.Disabled) throw new InvalidOperationException("Drum preview");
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
        if (_draft.Objects.Length >= StadiumFile.MaxObjects) return;
        var item = preset.Place(Stands);
        Append(item);
        if (item.Crowd?.Enabled == true) _fanPlay.ButtonPressed = true;
        if (item.Animation != null || item.Effect != null || item.Cloth != null || item.Slides?.Length > 1) _play.ButtonPressed = true;
    }
}
