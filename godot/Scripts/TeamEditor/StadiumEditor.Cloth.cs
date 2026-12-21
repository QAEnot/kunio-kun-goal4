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
    private readonly VBoxContainer _clothTools = new();
    private readonly CheckBox _waveCloth = new();
    private readonly SpinBox _amplitude = new() { MinValue = 1, MaxValue = 12, Suffix = "px" };
    private readonly SpinBox _speed = new() { MinValue = 1, MaxValue = 12 };
    private HBoxContainer _clothSettings = null!;
    private bool _syncCloth;

    private void BuildClothTools()
    {
        _properties.AddChild(_clothTools);
        _properties.MoveChild(_clothTools, _boardTools.GetIndex());
        Row(_clothTools, _waveCloth, _play);
        BuildEffectTools();
        _clothSettings = Row(_clothTools, new Label { Text = L("Размах", "Travel") }, _amplitude,
            new Label { Text = L("Скорость", "Speed") }, _speed);
        _amplitude.TooltipText = L("Размах ограничен высотой объекта", "Travel is limited by the object height");
        _speed.TooltipText = L("1 — медленно, 12 — быстро", "1 slow, 12 fast");
        _waveCloth.Toggled += on =>
        {
            if (_syncCloth || SelectedObject is not { } item) return;
            Replace(item with { Cloth = on ? new StadiumCloth() : null });
            RefreshObjects();
            _play.ButtonPressed = on;
        };
        _amplitude.ValueChanged += _ => AdjustCloth();
        _speed.ValueChanged += _ => AdjustCloth();
    }

    private void AdjustCloth()
    {
        if (_syncCloth || SelectedObject is not { Cloth: not null } item) return;
        Replace(item with { Cloth = new StadiumCloth((int)_amplitude.Value, 13 - (int)_speed.Value) });
        _play.ButtonPressed = true;
    }

    private void SyncCloth()
    {
        _syncCloth = true;
        var item = SelectedObject;
        _waveCloth.Visible = item?.Kind is StadiumObjectKind.Flag or StadiumObjectKind.Banner;
        _clothTools.Visible = _waveCloth.Visible || item?.Effect != null || item?.Animation != null;
        SyncEffect(item);
        _waveCloth.Text = item?.Kind == StadiumObjectKind.Flag ? L("Развевать флаг", "Wave flag") : L("Растяжка", "Fabric banner");
        _waveCloth.ButtonPressed = _clothSettings.Visible = item?.Cloth != null;
        _play.Disabled = item?.Animation == null && item?.Effect == null && item?.Cloth == null && item?.Slides is not { Length: > 1 };
        if (item?.Cloth is { } motion)
        {
            _amplitude.Value = motion.Amplitude;
            _speed.Value = 13 - motion.Ticks;
        }
        _syncCloth = false;
    }

    private bool PlayDecorations()
    {
        _animation ??= StadiumChoice.Skin(_draft)!;
        long tick = (long)(_elapsed * 60);
        return AnimateExample(_animation, SelectedObject, tick);
    }

    private void SmokeCloth()
    {
        SelectItem(2);
        _waveCloth.ButtonPressed = true;
        _amplitude.Value = 3;
        _speed.Value = 9;
        if (SelectedObject?.Cloth != new StadiumCloth(3, 4)) throw new InvalidOperationException("Cloth controls");
        Restore(_undo, _redo);
        if (SelectedObject!.Cloth?.Ticks != 3) throw new InvalidOperationException("Wave undo");
        Restore(_redo, _undo);
        _play.ButtonPressed = true;
        RenderPreview();
        var first = _pixels.ToArray();
        _elapsed = 0.3;
        RenderPreview();
        if (Enumerable.Range(0, 48).All(y => first.AsSpan((144 + y) * 512, 256).SequenceEqual(_pixels.AsSpan((144 + y) * 512, 256))))
            throw new InvalidOperationException("Frozen fabric banner");
        if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } dir)
        {
            using var image = Image.CreateFromData(512, 240, false, Image.Format.Rgb8, _rgb);
            File.WriteAllBytes(Path.Combine(dir, "stadium-wave.png"), image.SavePngToBuffer());
        }
        _play.ButtonPressed = false;
        GD.Print("KUNIO SMOKE CLOTH flag, banner, controls, undo, redo and preview OK");
    }
}
