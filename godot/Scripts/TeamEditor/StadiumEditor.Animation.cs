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
    private Window? _clipWindow;
    private readonly OptionButton _sceneEvent = Choice();
    private readonly Button _scenePlay = new() { ToggleMode = true };
    private StadiumSkin? _sceneSkin;
    private double _sceneTime;
    private StadiumAnimation _clip = null!;
    private int _celIndex, _clipTarget, _previewIndex;
    private int[] _timings = [];
    private bool _syncClip;
    private double _clipTime;
    private sealed record ClipState(StadiumAnimation Clip, int Index, int[] Targets, Rect2I? Selection);
    private readonly List<ClipState> _past = new(), _future = new();
    private readonly List<ImageTexture> _thumbnailsClip = new();
    private readonly StadiumAnimationCanvas _drawing = new()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill,
        TextureFilter = TextureFilterEnum.Nearest, MouseDefaultCursorShape = CursorShape.Cross
    };
    private readonly TextureRect _clipSample = new()
    {
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        TextureFilter = TextureFilterEnum.Nearest, CustomMinimumSize = new Vector2(0, 68), SizeFlagsVertical = SizeFlags.ExpandFill
    };
    private readonly SpinBox _cellW = Count(256), _cellH = Count(192), _duration = Count(600),
        _columns = Count(32), _rows = Count(32);
    private readonly OptionButton _loopMode = Choice(), _activation = Choice(), _scaleClip = Choice();
    private readonly CheckBox _onion = new(), _showGrid = new() { ButtonPressed = true };
    private readonly HBoxContainer _strip = new();
    private readonly ScrollContainer _timeline = new() { VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
        CustomMinimumSize = new Vector2(0, 94) };
    private readonly Label _clipStatus = new() { ClipText = true }, _timing = new();
    private readonly ColorRect _pickedInk = new() { CustomMinimumSize = new Vector2(30, 0) };
    private Button _newClip = null!, _editClip = null!, _playClip = null!, _undoClip = null!, _redoClip = null!,
        _beforeCel = null!, _afterCel = null!, _cloneCel = null!, _newCel = null!, _dropCel = null!;
    private static SpinBox Count(int max) => new() { MinValue = 1, MaxValue = max, Value = 1 };

    private void BuildAnimationButtons()
    {
        BuildAnimationWindow();
        var row = Row(_objects);
        _newClip = AddButton(row, L("+ Анимация", "+ Animation"), () => OpenAnimation(false));
        _editClip = AddButton(row, "", () => OpenAnimation(true));
        _scenePlay.Text = L("Все слои", "Play layers");
        Row(_objects, _scenePlay, _sceneEvent);
        AddButton(_objects, L("Шкала времени…", "Timeline…"), OpenTracks);
        SceneOptions(_sceneEvent, StartScene);
        _scenePlay.Toggled += playing =>
        {
            if (playing) StartScene();
            else StopScene();
        };
    }

    private void StartScene()
    {
        StopSound();
        StopCrowd();
        _play.ButtonPressed = false;
        _scenePlay.SetPressedNoSignal(true);
        _scenePlay.Text = L("Стоп", "Stop");
        _sceneTime = 0;
        _sceneSkin = StadiumChoice.Skin(_draft);
        TickScene(0);
        _pending = true;
    }

    private void TickScene(double delta)
    {
        if (_sceneSkin == null) return;
        long before = (long)_sceneTime;
        _sceneTime += delta;
        _pending |= AnimateExample(_sceneSkin, null, (long)(_sceneTime * 60), SceneTrigger(_sceneEvent.Selected))
            || before != (long)_sceneTime;
    }

    private void SceneOptions(OptionButton events, Action restart) =>
        Options(events, _ => restart(), L("Игра", "Play"), L("Гол хозяев", "Home goal"),
            L("Гол гостей", "Away goal"), L("Промах", "Miss"), L("Победа", "Victory"));

    private static ClipTrigger SceneTrigger(int index) => index switch
    {
        1 => ClipTrigger.HomeGoal,
        2 => ClipTrigger.AwayGoal,
        3 => ClipTrigger.Miss,
        4 => ClipTrigger.Victory,
        _ => ClipTrigger.Always
    };

    private void StopScene()
    {
        if (_sceneSkin == null) return;
        _scenePlay.SetPressedNoSignal(false);
        _scenePlay.Text = L("Все слои", "Play layers");
        _sceneSkin = null;
        _pending = true;
    }

    private void SyncAnimationButtons()
    {
        _newClip.Disabled = _draft.Objects.Length >= StadiumFile.MaxObjects;
        _editClip.Visible = _properties.Visible && (SelectedObject?.Animation != null || SelectedObject?.Picture != null);
        _editClip.Text = SelectedObject?.Animation == null ? L("Оживить PNG", "Animate PNG") : L("Кадры…", "Edit frames…");
    }

    private void BuildAnimationWindow()
    {
        var win = _clipWindow = new Window
        {
            Title = L("Редактор анимации", "Animation editor"), Theme = EditorTheme.Build(), Transient = true,
            Exclusive = true, Visible = false, MinSize = new Vector2I(872, 604)
        };
        AddChild(win);
        win.CloseRequested += win.Hide;
        _drawing.Shortcut = PixelKey;
        var panel = new ColorRect { Color = EditorTheme.Panel };
        win.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var body = new VBoxContainer();
        panel.AddChild(body);
        body.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 12);
        var files = Row(body);
        BuildClipFiles(files);
        var tools = Row(body);
        _undoClip = AddButton(tools, L("Отменить", "Undo"), () => ClipHistory(_past, _future));
        _redoClip = AddButton(tools, L("Повторить", "Redo"), () => ClipHistory(_future, _past));
        Options(_paintTool, i => { _drawing.Tool = i; _drawing.Mark(_drawing.Selection); },
            L("Кисть", "Brush"), L("Ластик", "Eraser"), L("Заливка", "Fill"), L("Выделение", "Select"));
        _paintTool.TooltipText = L("B — кисть, E — ластик, G — заливка, M — выделение",
            "B brush, E eraser, G fill, M select");
        tools.AddChild(_paintTool);
        tools.AddChild(_pickedInk);
        _showGrid.Text = L("Сетка", "Grid");
        _onion.Text = L("Прошлый кадр", "Onion skin");
        tools.AddChild(_showGrid);
        tools.AddChild(_onion);
        _showGrid.Toggled += b => { _drawing.Grid = b; _drawing.QueueRedraw(); };
        _onion.Toggled += _ => ShowCel();
        Options(_scaleClip, _ => ShowCel(), L("Вписать", "Fit"), "2×", "4×", "8×", "16×", "32×");
        tools.AddChild(_scaleClip);
        BuildPixelTools(body);
        var split = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddChild(split);
        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        split.AddChild(left);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        left.AddChild(scroll);
        scroll.AddChild(_drawing);
        _drawing.Pick = ink => { _drawing.Ink = ink; _pickedInk.Color = NesColour(ink); };
        _drawing.Pick(0x31);
        var transform = Row(left);
        foreach (var (symbol, dx, dy) in new[] { ("←", -1, 0), ("→", 1, 0), ("↑", 0, -1), ("↓", 0, 1) })
            AddButton(transform, symbol, () => EditRegion(p => p.Shift(dx, dy)));
        AddButton(transform, L("Зеркало X", "Flip X"), () => EditRegion(p => p.Turn(PixelTurn.MirrorX)));
        AddButton(transform, L("Зеркало Y", "Flip Y"), () => EditRegion(p => p.Turn(PixelTurn.MirrorY)));
        AddButton(transform, L("Очистить", "Clear"), ClearPixels);
        var rotation = Row(left);
        AddButton(rotation, "−90°", () => RotatePixels(PixelTurn.Counterclockwise));
        AddButton(rotation, "+90°", () => RotatePixels(PixelTurn.Clockwise));
        var size = Row(rotation, new Label { Text = L("Холст", "Canvas") }, _cellW, new Label { Text = "×" }, _cellH);
        AddButton(size, L("Размер", "Resize"), ResizeClip).TooltipText = L(
            "Все кадры. Центр сохраняется, лишние края обрезаются.", "Center all frames and crop any overflow.");
        var side = new VBoxContainer { CustomMinimumSize = new Vector2(312, 0) };
        split.AddChild(side);
        var sample = new ColorRect { Color = EditorTheme.Background, SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 76) };
        side.AddChild(sample);
        sample.AddChild(_clipSample);
        _clipSample.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 4);
        var playback = Row(side);
        _playClip = new Button { ToggleMode = true };
        playback.AddChild(_playClip);
        _playClip.Toggled += on =>
        {
            _playClip.Text = on ? L("Пауза", "Pause") : L("Смотреть", "Preview");
            if (!on && _previewIndex >= 0 && Targets.Length == 1) PickCel(_previewIndex, false, false);
            if (on) _clipTime = _timings.Take(_celIndex).Sum() / (double)_previewRate;
            TickAnimation(0);
        };
        playback.AddChild(_timing);
        Options(_loopMode, i => ChangeClip(_clip with { Mode = (ClipMode)i }, _celIndex),
            L("Цикл", "Loop"), L("Туда и обратно", "Ping-pong"), L("Один раз", "Once"));
        Options(_activation, i => ChangeClip(_clip with { Trigger = (ClipTrigger)i }, _celIndex),
            L("Всегда", "Always"), L("Любой гол", "Any goal"), L("Гол хозяев", "Home goal"),
            L("Гол гостей", "Away goal"), L("Промах", "Miss"), L("Победа", "Victory"));
        Row(side, _loopMode, _activation);
        var palette = new GridContainer { Columns = 16 };
        palette.AddThemeConstantOverride("h_separation", 2);
        palette.AddThemeConstantOverride("v_separation", 2);
        side.AddChild(palette);
        for (byte i = 1; i <= 64; i++)
        {
            byte ink = i;
            var chip = new ColorRect { Color = NesColour(ink), CustomMinimumSize = new Vector2(17, 18),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, TooltipText = "$" + (ink - 1).ToString("X2") };
            chip.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) _drawing.Pick(ink); };
            palette.AddChild(chip);
        }
        side.AddChild(new Label { Text = L("ПКМ — стереть   •   Ctrl+ЛКМ — цвет", "Right to erase   •   Ctrl+left to pick") });
        side.AddChild(new Label { Text = L("Кадры   Ctrl — выбор   •   Shift — ряд", "Frames   Ctrl to toggle   •   Shift for range") });
        body.AddChild(_timeline);
        _timeline.AddChild(_strip);
        var frames = Row(body);
        _newCel = AddButton(frames, L("+ Кадр", "+ Frame"), () => InsertCel(false));
        _cloneCel = AddButton(frames, L("Копия", "Copy"), () => InsertCel(true));
        _beforeCel = AddButton(frames, "←", () => MoveCel(-1));
        _afterCel = AddButton(frames, "→", () => MoveCel(1));
        _dropCel = AddButton(frames, L("Удалить", "Delete"), RemoveCel);
        frames.AddChild(new Label { Text = L("Длительность", "Duration") });
        frames.AddChild(_duration);
        _duration.Suffix = L("т.", "ticks");
        _duration.TooltipText = L("60 тактов в секунду", "60 ticks per second");
        _duration.ValueChanged += n =>
        {
            if (!_syncClip && (int)n != CurrentCel.Ticks) ChangeCel(new StadiumCel((int)n, CurrentCel.Pixels));
        };
        AddButton(frames, L("Всем", "To all"), () => ChangeClip(_clip with
        {
            Frames = _clip.Frames.Select(c => new StadiumCel(CurrentCel.Ticks, c.Pixels)).ToArray()
        }, _celIndex));
        _animationControls = [files, size];
        _frameControls = frames;
        _clipStatus.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var bottom = Row(body, _clipStatus);
        AddButton(bottom, L("Отмена", "Cancel"), win.Hide);
        AddButton(bottom, L("Применить", "Apply"), ApplyAnimation);
    }

    private void OpenAnimation(bool edit)
    {
        if (edit ? !_editClip.Visible : _newClip.Disabled) return;
        StopScene();
        StopSound();
        _play.ButtonPressed = false;
        StopCrowd();
        _clipTarget = edit ? _selectedObject : -1;
        _columns.Value = _rows.Value = 1;
        var item = edit ? SelectedObject : null;
        if (item?.Animation != null) _clip = item.Animation.Copy();
        else if (item?.Picture is { } picture)
        {
            var pic = picture.FitInside(StadiumAnimation.MaxWidth, StadiumAnimation.MaxHeight);
            _clip = new StadiumAnimation(pic.Width, pic.Height, [new StadiumCel(6, pic.Pixels)]);
        }
        else _clip = new StadiumAnimation(32, 32, [new StadiumCel(6, new byte[1024])]);
        BeginPixels(PixelSource.Animation, 0);
    }

    private void ApplyAnimation()
    {
        _drawing.Finish();
        if (_pixelSource == PixelSource.Commentator)
        {
            _applyPortrait!(_clip.Copy());
            _clipWindow!.Hide();
            return;
        }
        if (_pixelSource != PixelSource.Animation) { ApplyFixedPixels(); return; }
        if (!_clip.Frames.Any(f => f.Pixels.Span.IndexOfAnyExcept((byte)0) >= 0))
        {
            _clipStatus.Text = L("Нарисуйте или импортируйте хотя бы один кадр.", "Draw or import at least one frame.");
            return;
        }
        if (_clipTarget < 0)
        {
            var bounds = FitSize(_clip.Width, _clip.Height, Math.Min(_clip.Width, 256), Math.Min(_clip.Height, Stands ? 144 : 184));
            Append(new StadiumObject(StadiumObjectKind.Animation, Stands, ((Stands ? 288 : MapWidth) - bounds.X) / 2,
                ((Stands ? 144 : MapHeight) - bounds.Y) / 2, bounds.X, bounds.Y, 1, 1) { Animation = _clip.Copy() });
        }
        else if (_clipTarget == _selectedObject && SelectedObject is { Locked: false } item)
        {
            Replace(item with { Kind = StadiumObjectKind.Animation, Picture = null, Animation = _clip.Copy() });
            RefreshObjects();
        }
        _clipWindow!.Hide();
        _play.ButtonPressed = true;
    }
}
