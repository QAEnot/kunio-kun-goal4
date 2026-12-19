using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

public partial class SkillsView
{
    private const int Width = SkillPhase.Width, Height = SkillPhase.Height;
    private Label _counter = null!;
    private readonly List<(int Phase, Vector2 Position, int Height, int Action, int Step)> _path = new();
    internal int PreviewHeight => _path.Count == 0 ? 0 : _path[_tick].Height;
    private Vector2 _centre, _extent;
    private double _elapsed;
    private int _tick;
    private bool _playing;

    // Replay the movement profiles on a flat pitch with no weather or other players.
    private void Restart()
    {
        InvalidateFrames();
        _path.Clear();
        _playing = false;
        _elapsed = 0;
        _tick = 0;
        var ram = new byte[ClassicMatch.StateSize];
        Vector2 min = Vector2.Zero, max = Vector2.Zero;
        int height = 0, action = 0x20;
        if (_skill!.InAir && KunioSession.Prg is { } source)
        {
            // An example press one step into a normal jump. In a match the player's
            // existing vertical velocity and height are carried through unchanged.
            CustomSkillState.Launch(ram, 0, SkillJump.Normal, source);
            ClassicMotionIntegrator.Integrate(ram, 0);
            height = ram[0x386];
            action = 0x30;
        }
        for (int i = 0; i < _skill!.Phases.Count; i++)
        {
            var p = _skill.Phases[i];
            if (i == _phase) _tick = _path.Count;
            for (int j = 0; j < p.Steps; j++)
            {
                if (KunioSession.Prg is { } rom && (!_skill.InAir || height > 0))
                {
                    if (height == 0 && j == 0 && p.Jump != SkillJump.None)
                    {
                        CustomSkillState.Launch(ram, 0, p.Jump, rom);
                        action = p.Jump == SkillJump.High ? 0x57 : 0x30;
                    }
                    CustomSkillState.ApplyVelocity(ram, 0, p.Direction, p.Speed, 0, rom);
                    if (action != 0x20) ClassicShot.ClampSpeed(ram, 0, rom);
                    ClassicMotionIntegrator.Integrate(ram, 0);
                    height = (short)(ram[0x386] | ram[0x399] << 8);
                    if (height <= 0 && action != 0x20)
                    {
                        height = 0;
                        action = 0x20;
                        ram[0x373] = ram[0x386] = ram[0x399] = 0;
                        ClassicVerticalMotion.Stop(ram, 0);
                    }
                }
                var pos = new Vector2((short)(ram[0x314] | ram[0x327] << 8), (short)(ram[0x34D] | ram[0x360] << 8));
                _path.Add((i, pos, height, action, j));
                min = min.Min(pos - new Vector2(0, height));
                max = max.Max(pos);
            }
        }
        _centre = (max + min) / 2;
        _extent = max - min;
        Redraw();
    }

    private void Toggle()
    {
        if (!_playing && !_loop.ButtonPressed && _tick + 1 == _path.Count) _tick = 0;
        _playing = !_playing;
        _elapsed = 0;
        Redraw();
    }

    public void StepPreview()
    {
        _playing = false;
        _tick = (_tick + 1) % _path.Count;
        Redraw();
    }

    public override void _Process(double delta)
    {
        if (!_playing || !IsVisibleInTree() || _skill == null) return;
        Advance(delta);
    }

    private void Advance(double delta)
    {
        _elapsed += delta * Rates[_rate.Selected];
        int steps = (int)_elapsed;
        if (steps < 1) return;
        _elapsed -= steps;
        if (!_loop.ButtonPressed && _tick + steps >= _path.Count)
        {
            _tick = _path.Count - 1;
            _playing = false;
        }
        else _tick = (_tick + steps) % _path.Count;
        Redraw();
    }

    private void Redraw()
    {
        if (_phase != _path[_tick].Phase) ShowPhase(_path[_tick].Phase);
        _play.Text = _t[_playing ? "editor.anim.pause" : "editor.anim.play"];
        _counter.Text = _t.Format("editor.moves.playhead", _path[_tick].Phase + 1, _tick + 1, _path.Count);
        if (_skill!.InAir || _skill.Phases.Any(p => p.Jump != SkillJump.None))
            _counter.Text += " · " + (_skill.InAir && PreviewHeight == 0 ? T("landed") : _t.Format("editor.moves.altitude", PreviewHeight));
        _canvas.QueueRedraw();
        _timeline.QueueRedraw();
    }

    private byte[] Frame(PhaseDraft p, int tick = -1)
    {
        if (p.Pixels != null) return p.Pixels;
        var art = _editor.ArtView;
        if (art.Image == null || art.Art == null) return [];
        int pose = p.Pose;
        if (pose < 0)
        {
            if (tick < 0) tick = _tick;
            var frames = art.Animations.States.FirstOrDefault(s => s.Index == _path[tick].Action)?.Frames;
            if (frames is not { Count: > 0 }) return [];
            pose = frames[tick % frames.Count];
        }
        var cell = TeamArtSheet.Layout(art.Image, art.Art, art.Body, _character, pose, _character == 5);
        for (int i = 0; i < cell.Index.Length; i++) cell.Index[i] &= 15;
        return cell.Index;
    }

    private Color Slot(int i) => _editor.ArtView.Colour(_character * 16 + i);

    private void DrawPreview()
    {
        if (_skill == null || _path.Count == 0 || _editor.ArtView.Art == null) return;
        var size = _canvas.Size;
        _canvas.DrawRect(new Rect2(Vector2.Zero, size), new Color("204839"));
        var centre = size / 2 + new Vector2(0, 30);
        float scale = Math.Clamp(Math.Min((size.X - 160) / Math.Max(1, _extent.X), (size.Y - 146) / Math.Max(1, _extent.Y)), 0, 3);
        Vector2 PositionOf(Vector2 pos) => (centre + (pos - _centre) * scale).Round();
        var last = PositionOf(_skill.InAir ? new Vector2(0, -_path[0].Height) : Vector2.Zero);
        for (int i = 0; i < _path.Count; i++)
        {
            var point = PositionOf(_path[i].Position - new Vector2(0, _path[i].Height));
            if (last != point) _canvas.DrawLine(last, point, i <= _tick ? new Color("ffdb68") : new Color("88c9a8"), 2);
            if (i == 0 || _path[i - 1].Phase != _path[i].Phase) _canvas.DrawCircle(last, 3, Colors.White);
            last = point;
        }
        var active = _path[_tick];
        if (_skill.InAir && active.Height == 0) return;
        var phase = _skill.Phases[active.Phase];
        var pixels = Frame(phase);
        var effect = SkillEffects.Frame(phase.Effect, active.Step).Span;
        var ground = PositionOf(active.Position);
        var at = PositionOf(active.Position - new Vector2(0, active.Height));
        if (active.Height > 0)
        {
            _canvas.DrawLine(ground - new Vector2(14, 0), ground + new Vector2(14, 0), new Color("112d24"), 5);
            _canvas.DrawLine(ground, at, new Color("88c9a8"), 1);
        }
        if (phase.Attack != SkillAttack.None && (phase.Attack != SkillAttack.Slide || active.Height == 0)
            && KunioSession.Prg is { } rom)
        {
            var area = ClassicBallCollision.AttackBounds(phase.Compile(), rom);
            var rect = new Rect2(at - new Vector2(area.Rear * 2, area.Side * 2),
                new Vector2((area.Rear + area.Front) * 2, area.Side * 4));
            _canvas.DrawRect(rect, new Color("ff654447"));
            _canvas.DrawRect(rect, new Color("ff9170"), false, 2);
        }
        if (phase.Protected)
            _canvas.DrawArc(at + new Vector2(0, -29), 39, 0, Mathf.Tau, 48, new Color("78eaff"), 2);
        for (int i = 0; i < Math.Max(pixels.Length, effect.Length); i++)
        {
            int v = i < effect.Length && effect[i] != 0 ? effect[i] : i < pixels.Length ? pixels[i] : 0;
            if (v == 0) continue;
            var point = new Vector2(SkillPhase.AnchorX - 1 - i % Width, i / Width - SkillPhase.AnchorY);
            _canvas.DrawRect(new Rect2(at + point * 2, new Vector2(2, 2)), Slot(v));
        }
        if (_skill.WithBall)
        {
            var ball = at + new Vector2(19, -6);
            _canvas.DrawCircle(ball, 9, Colors.Black);
            _canvas.DrawCircle(ball, 7, Colors.White);
            _canvas.DrawCircle(ball, 3, Colors.Black);
        }
    }

    private void ChoosePng(FileDialog dialog)
    {
        if (_playing) Toggle();
        dialog.PopupCentered(new Vector2I(800, 500));
    }

    private Window? _paintDialog;
    private Button _acceptFrame = null!;
    private Label _paintTitle = null!;
    internal ArtEditorView? Painter { get; private set; }
    private byte[] _initial = [];

    private void OpenPainter()
    {
        if (!PreparePainter()) return;
        _paintDialog!.PopupCenteredClamped(new Vector2I(862, 675), 0.96f);
    }

    // Work on a private copy. Cancel leaves the source pose, its shared head and the team untouched.
    internal bool PreparePainter()
    {
        if (!_editable || _skill == null) return false;
        if (_editor.ArtView.Art == null) { _status.Text = _t["editor.art.no_image"]; return false; }
        if (_playing) Toggle();
        if (_paintDialog == null)
        {
            // ConfirmationDialog consumes Esc before the canvas can cancel a selection or a colour preview.
            _paintDialog = new Window
            {
                Exclusive = true, Transient = true, Borderless = true, Visible = false, Theme = _editor.Theme
            };
            AddChild(_paintDialog);
            var background = new ColorRect { Color = EditorTheme.Panel };
            _paintDialog.AddChild(background);
            background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var layout = Put(background, new VBoxContainer());
            layout.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 10);
            var scroll = Put(layout, new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill });
            Painter = Put(scroll, new ArtEditorView(_t, frameMode: true) { SizeFlagsHorizontal = SizeFlags.ExpandFill });
            _paintTitle = new Label { Modulate = EditorTheme.Accent };
            Painter.AddChild(_paintTitle);
            Painter.MoveChild(_paintTitle, 0);
            var buttons = Put(layout, new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
            buttons.AddThemeConstantOverride("separation", 20);
            _acceptFrame = ButtonOf(buttons, _t["editor.art.accept_frame"], () => { if (ApplyPainting()) _paintDialog.Hide(); });
            ButtonOf(buttons, _t["editor.art.cancel"], _paintDialog.Hide);
            _paintDialog.CloseRequested += _paintDialog.Hide;
            Painter.PreviewChanged += () => _acceptFrame.Disabled = Painter.EditingColour;
        }
        _paintDialog.Title = _t.Format("editor.art.edit_frame", _phase + 1);
        _paintTitle.Text = _paintDialog.Title;
        _acceptFrame.Disabled = false;
        _initial = Frame(Phase);
        if (_initial.Length == 0) _initial = new byte[Width * Height];
        Painter!.OpenFrame(_editor.ArtView, _character, _initial, Phase.Layers);
        Painter.SetNeighbours(PhaseFrame(_phase - 1, last: true), PhaseFrame(_phase + 1));
        return true;
    }

    internal bool ApplyPainting()
    {
        if (!_editable || _skill == null || Painter?.Art == null || Painter.FramePixels is not { } pixels) return false;
        if (Painter.EditingColour) { Painter.Notify(_t["editor.art.finish_colour"]); return false; }
        if (!pixels.Any(v => v != 0)) { Painter.Notify(_t["editor.art.empty_frame"]); return false; }
        _editor.ArtView.SetPlayerColours(_character, Painter.Art.Colours[_character]);
        var layers = Painter.FrameLayers;
        if (!pixels.AsSpan().SequenceEqual(_initial) || !layers.AsSpan().SequenceEqual(Phase.Layers))
        {
            Phase.Pixels = pixels.ToArray();
            Phase.Layers = layers;
            Phase.Pose = -1;
            SelectPhase(_phase);
            Change();
        }
        _canvas.QueueRedraw();
        return true;
    }

    private FileDialog Dialog(FileDialog.FileModeEnum mode, Action<string> selected)
    {
        var dialog = new FileDialog { FileMode = mode, Access = FileDialog.AccessEnum.Filesystem, Filters = ["*.png"] };
        dialog.FileSelected += path => selected(path);
        AddChild(dialog);
        return dialog;
    }

    private void ImportFile(string path)
    {
        try
        {
            if (new FileInfo(path).Length > 1024 * 1024 || !ImportPng(File.ReadAllBytes(path))) _status.Text = T("badpng");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _status.Text = e.Message; }
    }

    public bool ImportPng(byte[] bytes)
    {
        if (!_editable || _skill == null || _editor.ArtView.Art == null || bytes.Length is < 33 or > 1024 * 1024 ||
            BinaryPrimitives.ReadUInt64BigEndian(bytes) != 0x89504E470D0A1A0AUL ||
            BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(16)) != Width ||
            BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(20)) != Height) return false;
        using var img = new Image();
        if (img.LoadPngFromBuffer(bytes) != Error.Ok || img.GetWidth() != Width || img.GetHeight() != Height) return false;
        var palette = Enumerable.Range(1, 15).Select(Slot).ToArray();
        var pixels = new byte[Width * Height];
        for (int i = 0; i < pixels.Length; i++)
        {
            var c = img.GetPixel(i % Width, i / Width);
            if (c.A < 0.5f) continue;
            float best = float.MaxValue;
            for (int j = 0; j < palette.Length; j++)
            {
                Color diff = c - palette[j];
                float distance = diff.R * diff.R + diff.G * diff.G + diff.B * diff.B;
                if (distance >= best) continue;
                best = distance;
                pixels[i] = (byte)(j + 1);
            }
        }
        if (!pixels.Any(v => v != 0)) return false;
        Phase.Pixels = pixels;
        Phase.Layers = null;
        Phase.Pose = -1;
        SelectPhase(_phase);
        Change();
        return true;
    }

    public byte[] ExportPng()
    {
        if (_skill == null || _editor.ArtView.Art == null) return [];
        var pixels = Frame(Phase);
        if (pixels.Length == 0) return [];
        using var image = Image.CreateEmpty(Width, Height, false, Image.Format.Rgba8);
        image.Fill(Colors.Transparent);
        for (int i = 0; i < pixels.Length; i++)
            if (pixels[i] != 0) image.SetPixel(i % Width, i / Width, Slot(pixels[i]));
        return image.SavePngToBuffer();
    }

    private void ExportFile(string path)
    {
        try
        {
            var data = ExportPng();
            if (data.Length == 0) { _status.Text = T("badpng"); return; }
            File.WriteAllBytes(path, data);
            _status.Text = path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _status.Text = e.Message; }
    }
}
