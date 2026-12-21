using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Game.Content.Packs;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    // Changes are isolated until Apply. Each edit replaces immutable layer records in the array.
    private Window? _timeWindow;
    private Control _ruler = null!, _stage = null!;
    private ScrollContainer _rowsScroll = null!;
    private Button _runTime = null!, _undoTime = null!, _redoTime = null!, _keyRemove = null!, _syncTime = null!,
        _keySet = null!, _cutTime = null!, _addTime = null!, _editTime = null!;
    private Label _timeHint = null!, _timeName = null!;
    private SpinBox _timeAt = null!, _timeLength = null!, _startAt = null!, _spanTicks = null!, _shiftX = null!, _shiftY = null!;
    private OptionButton _timeEvent = null!;
    private StadiumSkin? _stageSkin;
    private ImageTexture? _stageImage;
    private StadiumObject[] _tracksDraft = [];
    private int[] _trackRows = [];
    private readonly HashSet<int> _partners = new();
    private readonly List<(StadiumObject[], int)> _timePast = new(), _timeFuture = new();
    private int _focusLayer, _frameAt, _loopLength;
    private double _fraction;
    private bool _seeking;
    private const int NameWidth = 188, TrackHeight = 30;
    private ClipTrigger TrackEvent => (ClipTrigger)_timeEvent.Selected;
    private int TimeLimit => TrackEvent == ClipTrigger.Always ? _loopLength : StadiumTimeline.EventTicks;
    private StadiumObject FocusLayer => _tracksDraft[_focusLayer];
    private StadiumSegment? CurrentSegment => FocusLayer.Timeline?.Segments.FirstOrDefault(s =>
        s.Trigger == TrackEvent && _frameAt >= s.Start && _frameAt < s.Start + s.Length);

    private void BuildTimeWindow()
    {
        var win = _timeWindow = new Window { Title = L("Шкала времени • Слои", "Layer timeline"),
            Theme = EditorTheme.Build(), Transient = true, Exclusive = true, Visible = false, MinSize = new Vector2I(872, 600) };
        AddChild(win);
        win.CloseRequested += win.Hide;
        win.VisibilityChanged += () =>
        {
            if (win.Visible) return;
            _stageSkin = null;
            _stageImage = null;
            _tracksDraft = [];
            _timePast.Clear();
            _timeFuture.Clear();
            _dragAnchor = null;
        };
        win.WindowInput += e =>
        {
            if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
            if (key.Keycode == Key.Escape) win.Hide();
            if (key.CtrlPressed && key.Keycode == Key.Z) TimeHistory(_timePast, _timeFuture);
            if (key.CtrlPressed && key.Keycode == Key.Y) TimeHistory(_timeFuture, _timePast);
        };
        var panel = new ColorRect { Color = EditorTheme.Background };
        win.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var body = new VBoxContainer();
        panel.AddChild(body);
        body.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 12);
        var transport = Row(body);
        _timeEvent = Choice();
        Options(_timeEvent, _ => Seek(0), L("Игра", "Play"), L("Любой гол", "Any goal"),
            L("Гол хозяев", "Home goal"), L("Гол гостей", "Away goal"), L("Промах", "Miss"), L("Победа", "Victory"));
        transport.AddChild(_timeEvent);
        AddButton(transport, "−1", () => Seek((_frameAt + TimeLimit - 1) % TimeLimit));
        _runTime = new Button { Text = L("Пуск", "Play"), ToggleMode = true };
        transport.AddChild(_runTime);
        _runTime.Toggled += on => _runTime.Text = on ? L("Пауза", "Pause") : L("Пуск", "Play");
        AddButton(transport, "+1", () => Seek((_frameAt + 1) % TimeLimit));
        SpinBox Number(int min, int max) => new() { MinValue = min, MaxValue = max, Step = 1, CustomMinimumSize = new(96, 0) };
        _timeAt = Number(0, StadiumTimeline.MaxPeriod - 1);
        _timeAt.ValueChanged += n => Seek((int)n);
        transport.AddChild(_timeAt);
        transport.AddChild(new Label { Text = L("такт • 60/с", "tick • 60/s") });
        _timeLength = Number(1, StadiumTimeline.MaxPeriod);
        _timeLength.TooltipText = L("Длина игрового цикла в тактах. Реакции длятся 120 тактов.", "Play cycle in ticks. Reactions last 120 ticks.");
        transport.AddChild(_timeLength);
        AddButton(transport, L("Задать цикл", "Set cycle"), SetPeriod).TooltipText =
            L("Общий период для дорожек на этой карте", "Common period for tracks on this map");

        var split = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.4f };
        split.AddThemeConstantOverride("separation", 12);
        body.AddChild(split);
        _stage = new Control { Name = "Stage", SizeFlagsHorizontal = SizeFlags.ExpandFill, TextureFilter = TextureFilterEnum.Nearest,
            MouseDefaultCursorShape = CursorShape.Cross, ClipContents = true,
            TooltipText = L("Перетащите выбранный объект, чтобы поставить ключ", "Drag the selected layer to set a position key") };
        split.AddChild(_stage);
        _stage.Draw += DrawStage;
        _stage.GuiInput += StageInput;
        var tools = new VBoxContainer { CustomMinimumSize = new(318, 0) };
        split.AddChild(tools);
        _timeName = new Label { ClipText = true };
        tools.AddChild(_timeName);
        _startAt = Number(0, StadiumTimeline.MaxPeriod - 1);
        _spanTicks = Number(1, StadiumTimeline.MaxPeriod);
        Row(tools, new Label { Text = L("Старт", "Start") }, _startAt, new Label { Text = L("Длина", "Length") }, _spanTicks);
        var ranges = Row(tools);
        _addTime = AddButton(ranges, L("+ Отрезок", "+ Segment"), () => SetSegment(true));
        _editTime = AddButton(ranges, L("Изменить", "Update"), () => SetSegment(false));
        _cutTime = AddButton(ranges, L("Удалить", "Delete"), RemoveSegment);
        tools.AddChild(new HSeparator());
        _shiftX = Number(-MapMaxX, MapMaxX);
        _shiftY = Number(-MapMaxY, MapMaxY);
        Row(tools, new Label { Text = "ΔX" }, _shiftX, new Label { Text = "ΔY" }, _shiftY);
        var keys = Row(tools);
        _keySet = AddButton(keys, L("Поставить ключ", "Set key"), () => SetPosition(false));
        _keyRemove = AddButton(keys, L("Убрать ключ", "Remove key"), () => SetPosition(true));
        _syncTime = AddButton(tools, L("Синхронизировать отмеченные", "Sync checked layers"), SyncSegments);
        _syncTime.TooltipText = L("Копирует старт, длину и цикл выбранного отрезка на отмеченные слои.",
            "Copy start, duration and period to checked layers.");

        _rowsScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new(0, 126) };
        body.AddChild(_rowsScroll);
        _ruler = new Control { Name = "TrackRuler", SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseDefaultCursorShape = CursorShape.PointingHand };
        _rowsScroll.AddChild(_ruler);
        _ruler.Draw += DrawRuler;
        _ruler.GuiInput += RulerInput;
        _timeHint = new Label { ClipText = true };
        body.AddChild(_timeHint);
        var actions = Row(body);
        _undoTime = AddButton(actions, L("Отменить", "Undo"), () => TimeHistory(_timePast, _timeFuture));
        _redoTime = AddButton(actions, L("Повторить", "Redo"), () => TimeHistory(_timeFuture, _timePast));
        actions.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        AddButton(actions, L("Применить", "Apply"), ApplyTracks);
        AddButton(actions, L("Закрыть без изменений", "Discard"), win.Hide);
    }

    private const int MapMaxX = StadiumFile.PitchWidth, MapMaxY = StadiumFile.PitchHeight;

    private void OpenTracks()
    {
        _trackRows = Enumerable.Range(0, _draft.Objects.Length).Where(i => _draft.Objects[i].Stands == Stands).Reverse().ToArray();
        if (_trackRows.Length == 0) { Message(L("Сначала добавьте объект на карту", "Add an object to the map first")); return; }
        if (_timeWindow == null) BuildTimeWindow();
        StopScene();
        StopSound();
        StopCrowd();
        _play.ButtonPressed = false;
        _tracksDraft = _draft.Objects.ToArray();
        _focusLayer = _trackRows.Contains(_selectedObject) ? _selectedObject : _trackRows[0];
        _partners.Clear();
        foreach (int i in PickedLayers()) if (i != _focusLayer && !_tracksDraft[i].Locked) _partners.Add(i);
        _timePast.Clear();
        _timeFuture.Clear();
        _loopLength = _trackRows.Select(i => _tracksDraft[i].Timeline?.Period ?? 0).Max();
        if (_loopLength == 0) _loopLength = StadiumTimeline.DefaultPeriod;
        _seeking = false;
        _timeEvent.Selected = (int)(FocusLayer.Timeline?.Segments[0].Trigger ?? FocusLayer.Animation?.Trigger ?? ClipTrigger.Always);
        _ruler.CustomMinimumSize = new(0, (_trackRows.Length + 1) * TrackHeight);
        _timeWindow!.PopupCenteredClamped(new Vector2I(1110, 720), 0.96f);
        _rowsScroll.ScrollVertical = Math.Max(0, Array.IndexOf(_trackRows, _focusLayer) * TrackHeight - TrackHeight);
        RebuildStage(FocusLayer.Timeline?.Segments[0].Start ?? 0);
    }

    private void RebuildStage(int tick)
    {
        _stageSkin = StadiumChoice.Skin(_draft with { Objects = _tracksDraft })!;
        _timeLength.Value = _loopLength;
        Seek(tick);
    }

    private void Seek(int tick)
    {
        if (_tracksDraft.Length == 0) return;
        _runTime.ButtonPressed = false;
        _fraction = 0;
        _frameAt = Math.Clamp(tick, 0, TimeLimit - 1);
        _dragAnchor = null;
        RefreshTime();
        ShowTime();
    }

    private void TimeHint(string message) => _timeHint.TooltipText = _timeHint.Text = message;

    private void RefreshTime()
    {
        var item = FocusLayer;
        var segment = CurrentSegment;
        _timeName.Text = LayerTitle(item) + (item.Timeline is { } t ? L($" • цикл {t.Period}", $" • cycle {t.Period}") : "");
        _timeName.TooltipText = _timeName.Text;
        _timeAt.SetValueNoSignal(_frameAt);
        _startAt.Value = segment?.Start ?? _frameAt;
        int next = item.Timeline?.Segments.Where(s => s.Trigger == TrackEvent && s.Start > _frameAt)
            .Select(s => s.Start).DefaultIfEmpty(TimeLimit).Min() ?? TimeLimit;
        _spanTicks.Value = segment?.Length ?? Math.Min(60, next - _frameAt);
        var pos = segment?.Offset(_frameAt - segment.Start) ?? (0, 0);
        _shiftX.Value = pos.Item1;
        _shiftY.Value = pos.Item2;
        _keySet.Disabled = _cutTime.Disabled = _editTime.Disabled = item.Locked || segment == null;
        _addTime.Disabled = item.Locked;
        _keyRemove.Disabled = item.Locked || segment == null || !segment.Keys.Any(k => k.Tick == _frameAt - segment.Start);
        _syncTime.Disabled = segment == null || !_partners.Any(i => i != _focusLayer);
        _undoTime.Disabled = _timePast.Count == 0;
        _redoTime.Disabled = _timeFuture.Count == 0;
        _ruler.QueueRedraw();
        TimeHint(item.Locked ? L("Слой закреплён", "Layer locked") : segment == null ?
            L("Выберите такт и добавьте отрезок. Вне отрезков этой дорожки слой скрыт.", "Choose a tick and add a segment. Gaps hide the layer.") :
            L("Тяните объект для записи ключа. Для синхронизации отметьте слои слева.", "Drag the object to set a key. Check layers on the left to synchronize."));
    }

    private void ShowTime()
    {
        if (_stageSkin == null) return;
        var trigger = TrackEvent;
        bool goal = trigger is ClipTrigger.Goal or ClipTrigger.HomeGoal or ClipTrigger.AwayGoal;
        int side = trigger == ClipTrigger.AwayGoal ? 1 : 0;
        var reaction = goal ? StadiumSkin.Reaction.Goal : trigger == ClipTrigger.Miss ? StadiumSkin.Reaction.Miss :
            trigger == ClipTrigger.Victory ? StadiumSkin.Reaction.Victory : StadiumSkin.Reaction.Idle;
        _stageSkin.ShowBoards(_frameAt / 60);
        _stageSkin.ShowDecorations(_frameAt, goal ? _frameAt : -1, side, reaction, _frameAt);
        _stageSkin.ShowCrowd(reaction, side, _frameAt);
        using var img = RenderBrowser(_draft, _stageSkin, Stands, (FieldSurface)_surface.Selected);
        if (_stageImage == null) _stageImage = ImageTexture.CreateFromImage(img);
        else _stageImage.Update(img);
        _stage.QueueRedraw();
    }

    private void TickTime(double delta)
    {
        if (!_runTime.ButtonPressed || _tracksDraft.Length == 0) return;
        _fraction += delta * 60;
        int steps = (int)_fraction;
        if (steps == 0) return;
        _fraction -= steps;
        _frameAt = (_frameAt + steps) % TimeLimit;
        RefreshTime();
        ShowTime();
    }

    private void ApplyTracks()
    {
        if (!_tracksDraft.SequenceEqual(_draft.Objects))
        {
            Snapshot();
            _draft = _draft with { Objects = _tracksDraft };
            _selectedObject = _focusLayer;
            RefreshObjects();
            Edit();
        }
        _timeWindow!.Hide();
    }
}
