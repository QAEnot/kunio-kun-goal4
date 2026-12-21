using System;
using System.IO;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Game.Content.Packs;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private readonly VBoxContainer _fanPanel = new(), _fanControls = new(), _fanDrawing = new();
    private readonly CheckBox _animatedFans = new(), _wave = new(), _drawFan = new();
    private readonly OptionButton _support = Choice(), _reaction = Choice(), _pose = Choice(), _frameList = Choice();
    private readonly SpinBox _ticks = new() { MinValue = 2, MaxValue = 60 };
    private readonly Button _fanPlay = new() { ToggleMode = true };
    private readonly ColorRect _fanChip = new() { CustomMinimumSize = new Vector2(26, 0) };
    private readonly Control _fanGrid = new() { CustomMinimumSize = new Vector2(192, 224),
        SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseDefaultCursorShape = CursorShape.Cross };
    private Button _cloneFrame = null!, _deleteFrame = null!, _leftFrame = null!, _rightFrame = null!;
    private byte _fanInk = 0x31;
    private StadiumSkin? _fanPreview;
    private int _frameIndex;
    private double _fanTime;
    private bool _syncFan;

    private void BuildCrowdTools()
    {
        _properties.AddChild(_fanPanel);
        _animatedFans.Text = L("Анимация сектора", "Animate fans");
        _animatedFans.Toggled += enabled =>
        {
            if (_syncFan || SelectedObject is not { Kind: StadiumObjectKind.Fans } item) return;
            Replace(item with { Crowd = (item.Crowd ?? StadiumCrowd.Default()) with { Enabled = enabled } });
            SyncCrowd();
        };
        var top = Row(_fanPanel, _animatedFans);
        _fanPlay.Text = L("Просмотр", "Preview");
        _fanPlay.Toggled += playing =>
        {
            if (playing) { StopScene(); StopSound(); }
            _fanPlay.Text = playing ? L("Стоп", "Stop") : L("Просмотр", "Preview");
            _fanTime = 0;
            _fanPreview = null;
            _pending = true;
        };
        top.AddChild(_fanPlay);
        _fanPanel.AddChild(_fanControls);
        _wave.Text = L("Волна", "Wave");
        Options(_support, i => UpdateCrowd(c => c with { Side = i }), L("За хозяев", "Home fans"), L("За гостей", "Away fans"));
        _wave.Toggled += v => UpdateCrowd(c => c with { Wave = v });
        Row(_fanControls, _support, _wave);
        Options(_reaction, _ => { _frameIndex = 0; SyncCrowd(); }, L("Ожидание", "Idle"), L("Гол", "Goal"),
            L("Промах", "Miss"), L("Победа", "Victory"), L("Поражение", "Defeat"));
        Row(_fanControls, new Label { Text = L("Реакция", "Reaction") }, _reaction);
        _frameList.ItemSelected += i => { _frameIndex = (int)i; SyncCrowd(); };
        var controls = Row(_fanControls, _frameList);
        _leftFrame = AddButton(controls, "←", () => ShiftFrame(-1));
        _rightFrame = AddButton(controls, "→", () => ShiftFrame(1));
        _cloneFrame = AddButton(controls, "+", () =>
        {
            var frames = Frames.ToList();
            frames.Insert(_frameIndex + 1, frames[_frameIndex]);
            _frameIndex++;
            SetFrames(frames.ToArray());
        });
        _cloneFrame.TooltipText = L("Копировать кадр", "Duplicate frame");
        _deleteFrame = AddButton(controls, "−", () => SetFrames(Frames.Where((_, i) => i != _frameIndex).ToArray()));
        _deleteFrame.TooltipText = L("Удалить кадр", "Delete frame");
        Options(_pose, i => UpdateFrame(f => f with { Pose = (FanPose)i, Source = null }),
            L("Стоит", "Standing"), L("Хлопает", "Clapping"), L("Руки вверх", "Cheering"), L("Прыжок", "Jump"),
            L("Шарф", "Scarf"), L("Влево", "Left"), L("Вправо", "Right"), L("Огорчение", "Dismay"));
        _pose.AddItem(L("Из PNG", "From PNG"));
        _pose.SetItemDisabled(_pose.ItemCount - 1, true);
        _ticks.Suffix = "/ 60 " + L("с", "s");
        _ticks.TooltipText = L("Длительность кадра в долях секунды", "Frame duration in sixtieths of a second");
        _ticks.ValueChanged += n => UpdateFrame(f => f with { Ticks = (int)n });
        Row(_fanControls, _pose, _ticks);
        _drawFan.Text = L("Рисовать кадр 12×14", "Paint frame 12×14");
        _drawFan.Toggled += on =>
        {
            _fanDrawing.Visible = on && _fanPanel.Visible && _fanControls.Visible && _canvas.ObjectMode;
            if (on) StopCrowd();
        };
        Row(_fanControls, _drawFan);
        AddButton(_fanControls, L("Редактор пикселей…", "Pixel editor…"), OpenFanPixels);
        var sheet = Row(_fanControls);
        SheetButton(sheet, false);
        SheetButton(sheet, true);
    }

    private FanFrame[] Frames => SelectedObject!.Crowd!.Reactions[_reaction.Selected];

    private void UpdateCrowd(Func<StadiumCrowd, StadiumCrowd> change)
    {
        if (_syncFan || SelectedObject is not { Crowd: { } crowd } item) return;
        Replace(item with { Crowd = change(crowd) });
        SyncCrowd();
    }

    private void SetFrames(FanFrame[] frames) => UpdateCrowd(c =>
    {
        var next = c.Copy();
        next.Reactions[_reaction.Selected] = frames;
        return next;
    });

    private void UpdateFrame(Func<FanFrame, FanFrame> change)
    {
        if (_syncFan || SelectedObject?.Crowd == null) return;
        var frames = Frames.ToArray();
        frames[_frameIndex] = change(frames[_frameIndex]);
        SetFrames(frames);
    }

    private void ShiftFrame(int delta)
    {
        var frames = Frames.ToArray();
        int i = _frameIndex;
        _frameIndex += delta;
        (frames[i], frames[_frameIndex]) = (frames[_frameIndex], frames[i]);
        SetFrames(frames);
    }

    private void StopCrowd()
    {
        _fanPlay.ButtonPressed = false;
        _fanPreview = null;
        _fanGrid.QueueRedraw();
        _pending = true;
    }

    private void SyncCrowd()
    {
        StopCrowd();
        _syncFan = true;
        _fanPanel.Visible = SelectedObject?.Kind == StadiumObjectKind.Fans;
        var crowd = SelectedObject?.Crowd is { Enabled: true } active ? active : null;
        _animatedFans.ButtonPressed = _fanPlay.Visible = _fanControls.Visible = crowd != null;
        _fanDrawing.Visible = _canvas.ObjectMode && crowd != null && _drawFan.ButtonPressed;
        if (crowd != null)
        {
            _support.Selected = crowd.Side;
            _wave.ButtonPressed = crowd.Wave;
            var frames = Frames;
            _frameIndex = Math.Clamp(_frameIndex, 0, frames.Length - 1);
            _frameList.Clear();
            for (int i = 0; i < frames.Length; i++)
                _frameList.AddItem(L("Кадр ", "Frame ") + $"{i + 1} / {frames.Length}");
            _frameList.Selected = _frameIndex;
            _pose.Selected = frames[_frameIndex].Source == null ? (int)frames[_frameIndex].Pose : _pose.ItemCount - 1;
            _ticks.Value = frames[_frameIndex].Ticks;
            _leftFrame.Disabled = _frameIndex == 0;
            _rightFrame.Disabled = _frameIndex == frames.Length - 1;
            _deleteFrame.Disabled = frames.Length == 1;
            _cloneFrame.Disabled = frames.Length == StadiumCrowd.Limit;
        }
        _syncFan = false;
    }

    private bool PlayCrowd(StadiumCrowd crowd)
    {
        _fanPreview ??= StadiumChoice.Skin(_draft)!;
        long tick = (long)(_fanTime * 60);
        _fanPreview.ShowBoards(tick / 60);
        int goal = _reaction.Selected == (int)StadiumSkin.Reaction.Goal ? (int)(tick % 156) : -1;
        return _fanPreview.ShowDecorations(tick, goal, crowd.Side, (StadiumSkin.Reaction)_reaction.Selected, tick) |
            _fanPreview.ShowCrowd((StadiumSkin.Reaction)_reaction.Selected, crowd.Side, tick);
    }

    private void BuildFanGrid(Node inspector, ScrollContainer scroll)
    {
        _drawFan.Toggled += on =>
        {
            if (on) Callable.From(() => scroll.EnsureControlVisible(_fanGrid)).CallDeferred();
        };
        inspector.AddChild(_fanDrawing);
        _fanDrawing.Visible = false;
        _fanChip.Color = NesColour(_fanInk);
        var row = Row(_fanDrawing, _fanChip, new Label { Text = L("ПКМ стирает", "Right erases") });
        AddButton(row, L("Очистить", "Clear"), () => UpdateFrame(f => f with { Paint = null }));
        _fanDrawing.AddChild(_fanGrid);
        _fanGrid.Draw += () =>
        {
            if (SelectedObject is not { Crowd: not null } item) return;
            var pixels = item.FanPixels(Frames[_frameIndex]);
            for (int y = 0; y < 14; y++)
            for (int x = 0; x < 12; x++)
                _fanGrid.DrawRect(new Rect2(x * 16, y * 16, 15, 15), NesColour(pixels[y * 12 + x]));
        };
        bool drawing = false, first = false, erase = false;
        _fanGrid.GuiInput += e =>
        {
            if (e is InputEventMouseButton b && b.ButtonIndex is MouseButton.Left or MouseButton.Right)
            {
                drawing = first = b.Pressed;
                erase = b.ButtonIndex == MouseButton.Right;
            }
            if (!drawing || e is not InputEventMouse mouse || SelectedObject is not { Crowd: { } crowd } item) return;
            var point = (Vector2I)(mouse.Position / 16).Floor();
            if ((uint)point.X >= 12 || (uint)point.Y >= 14) return;
            int position = point.Y * 12 + point.X;
            var frame = Frames[_frameIndex];
            var pixels = frame.Paint?.Pixels.ToArray() ?? new byte[168];
            byte ink = erase ? (byte)0 : _fanInk;
            if (pixels[position] == ink) return;
            pixels[position] = ink;
            var next = crowd.Copy();
            next.Reactions[_reaction.Selected][_frameIndex] = frame with
                { Paint = pixels.Any(v => v != 0) ? new StadiumPicture(12, 14, pixels) : null };
            Replace(item with { Crowd = next }, first);
            first = false;
        };
    }

    private void SmokeCrowd()
    {
        _reaction.Selected = (int)StadiumSkin.Reaction.Goal;
        SyncCrowd();
        OpenFanPixels();
        MarkAll();
        var mask = new bool[168];
        mask[0] = true;
        PaintMask(mask, 0x11);
        ApplyAnimation();
        if (Frames.Any(f => f.Paint?.Pixels.Span[0] != 0x11)) throw new InvalidOperationException("Multi-frame fan paint");
        Restore(_undo, _redo);
        if (Frames.Any(f => f.Paint != null)) throw new InvalidOperationException("Multi-frame fan undo");
        _ticks.Value = 7;
        _drawFan.ButtonPressed = true;
        SetInk(0x27);
        using var press = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = new Vector2(2, 2) };
        _fanGrid.EmitSignal(Control.SignalName.GuiInput, press);
        press.Pressed = false;
        _fanGrid.EmitSignal(Control.SignalName.GuiInput, press);
        if (Frames[0].Paint?.Pixels.Span[0] != 0x27) throw new InvalidOperationException("Fan paint");
        Restore(_undo, _redo);
        if (Frames[0].Paint != null || Frames[0].Ticks != 7) throw new InvalidOperationException("Fan undo");
        Restore(_redo, _undo);
        _drawFan.ButtonPressed = false;
        _animatedFans.ButtonPressed = false;
        _animatedFans.ButtonPressed = true;
        if (Frames[0].Paint == null) throw new InvalidOperationException("Disabled fan lost paint");
        _cloneFrame.EmitSignal(Button.SignalName.Pressed);
        ShiftFrame(1);
        if (Frames.Length != 5 || Frames[2].Paint == null) throw new InvalidOperationException("Fan frame order");
        _deleteFrame.EmitSignal(Button.SignalName.Pressed);
        _fanPlay.ButtonPressed = true;
        RenderPreview();
        var original = _pixels.ToArray();
        _fanTime = 0.2;
        RenderPreview();
        if (original.SequenceEqual(_pixels)) throw new InvalidOperationException("Fan preview frozen");
        if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } dir)
        {
            using var image = Image.CreateFromData(512, 240, false, Image.Format.Rgb8, _rgb);
            File.WriteAllBytes(Path.Combine(dir, "crowd-goal.png"), image.SavePngToBuffer());
        }
        SmokeFanSheet();
        _reaction.Selected = 0;
        SyncCrowd();
        GD.Print("KUNIO SMOKE CROWD frame edit, order, paint, undo, redo and wave preview OK");
    }
}
