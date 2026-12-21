using System;
using System.IO;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    // TeamEditorSmoke runs against a private, disposable mods folder.
    private void SmokeSceneTracks()
    {
        var picture = new StadiumPicture(1, 1, new byte[] { 0x31 });
        var item = new StadiumObject(StadiumObjectKind.Picture, true, 10, 4, 8, 8, 1, 2) { Picture = picture };
        Open(NewFile() with { Objects = [item, item with { X = 60 }] });
        ObjectMode(true);
        SelectItem(0);
        OpenTracks();
        _timeLength.Value = 90;
        SetPeriod();
        _startAt.Value = 10;
        _spanTicks.Value = 30;
        SetSegment(true);
        Seek(30);
        _shiftX.Value = 20;
        SetPosition(false);
        _partners.Add(1);
        SyncSegments();
        Seek(20);
        byte Ink(int x) => _stageSkin!.StandPixel(x, 4, 0x0F, 0x30);
        if (Ink(10) != 0x0F || Ink(20) != 0x30 || Ink(60) != 0x30 || _shiftX.Value != 10)
            throw new InvalidOperationException("Motion key, shared clock or static ghost");
        Seek(5);
        if (Ink(10) != 0x0F || Ink(60) != 0x0F) throw new InvalidOperationException("Layer start delay");
        _timeEvent.Selected = (int)ClipTrigger.AwayGoal;
        Seek(4);
        _spanTicks.Value = 12;
        SetSegment(true);
        _shiftX.Value = 32;
        SetPosition(false);
        Seek(18);
        _spanTicks.Value = 4;
        SetSegment(true);
        if (CurrentSegment?.Start != 18) throw new InvalidOperationException("Second reaction");
        TimeHistory(_timePast, _timeFuture);
        if (CurrentSegment != null) throw new InvalidOperationException("Track undo");
        TimeHistory(_timeFuture, _timePast);
        Seek(4);
        if (Ink(42) != 0x30) throw new InvalidOperationException("Away trigger");
        _runTime.ButtonPressed = true;
        TickTime(0.25);
        if (_frameAt != 19 || Ink(10) != 0x30) throw new InvalidOperationException("Timeline playback");
        ApplyTracks();
        var skin = StadiumChoice.Skin(_draft)!;
        skin.ShowDecorations(82, 4, 1);
        if (skin.StandPixel(42, 4, 0x0F, 0x30) != 0x30) throw new InvalidOperationException("Match timeline");
        var template = Presets.AddLayers("Timed pair", _draft.Objects);
        var pair = Presets.Entries.Single(p => p.Id == template).PlaceAll(true, "Timed");
        Presets.Remove(template);
        if (pair[0].Timeline?.Segments.Length != 3 || pair[1].Timeline?.Period != 90)
            throw new InvalidOperationException("Library lost timeline");
        OpenTracks();
        RemoveSegment();
        _timeWindow!.Hide();
        if (_draft.Objects[0].Timeline?.Segments.Length != 3) throw new InvalidOperationException("Discard timeline");
        Restore(_undo, _redo);
        if (_draft.Objects.Any(o => o.Timeline != null)) throw new InvalidOperationException("Scene undo");
        GD.Print("KUNIO SMOKE SCENE TIMELINE movement, segments, sync, event, seek, history, discard, library and match OK");
    }

    private void SmokePixelTools()
    {
        Open(NewFile());
        ObjectMode(true);
        OpenAnimation(false);
        var original = new StadiumAnimation(4, 3,
        [
            new(3, new byte[] { 1, 8, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0 }),
            new(5, new byte[] { 2, 0, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0 }),
            new(9, new byte[] { 4, 6, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0 })
        ]);
        ChangeClip(original, 0);
        PickCel(2, true, false);
        _drawing.Mark(new Rect2I(0, 0, 2, 1));
        CopyPixels();
        StartPaste();
        if (!_drawing.Pasting) throw new InvalidOperationException("Paste preview");
        PastePixels(new(2, 1));
        if (_clip.Frames[0].Pixels.Span[6] != 1 || _clip.Frames[2].Pixels.Span[6] != 4 ||
            _clip.Frames[1] != original.Frames[1]) throw new InvalidOperationException("Multi-frame paste");
        RotatePixels(PixelTurn.Clockwise);
        if (_drawing.Region.Size != new Vector2I(1, 2)) throw new InvalidOperationException("Selection rotation");
        EditRegion(p => p.Turn(PixelTurn.MirrorY));
        if (CurrentCel.Pixels.Span[10] != 4 || CurrentCel.Ticks != 9) throw new InvalidOperationException("Mirror region");
        ClipHistory(_past, _future);
        if (CurrentCel.Pixels.Span[6] != 4 || Targets.Length != 2) throw new InvalidOperationException("Selection history");
        ClipHistory(_past, _future);
        if (_drawing.Region.Size.X != 2) throw new InvalidOperationException("Undo rotation");
        ClipHistory(_past, _future);
        if (_clip != original) throw new InvalidOperationException("Atomic paste undo");
        PickCel(1, false, false);
        StartPaste();
        if (_drawing.Pasting) throw new InvalidOperationException("Unequal clipboard counts");
        CopyPixels();
        PickCel(2, false, true);
        StartPaste();
        PastePixels(new(2, 1));
        if (_clip.Frames[2].Pixels.Span[6] != 2 || _clip.Frames[0] != original.Frames[0])
            throw new InvalidOperationException("Range stamp");
        _drawing.Mark(null);
        MarkAll();
        RotatePixels(PixelTurn.Clockwise);
        if (_clip.Width != 3 || _clip.Height != 4 || _clip.Frames[1].Pixels.Span[2] != 2)
            throw new InvalidOperationException("Rotate clip");
        _drawing.Flood(new(2, 0), 12);
        if (_clip.Frames.Any(f => f.Pixels.Span[2] != 12)) throw new InvalidOperationException("Per-frame flood");
        _clipWindow!.Hide();
        GD.Print("KUNIO SMOKE PIXEL TOOLS selection, clipboard, rotation, range, fill and undo OK");
    }

    private void SmokeLayersAndAnimation()
    {
        SmokeSceneTracks();
        SmokePixelTools();
        Open(NewFile());
        ObjectMode(true);
        var red = Enumerable.Repeat((byte)0x17, 16 * 12).ToArray();
        red[0] = 0;
        var first = EncodePng(red, 16, 12);
        var second = EncodePng(Enumerable.Repeat((byte)0x31, 16 * 12).ToArray(), 16, 12);
        OpenAnimation(false);
        ImportClip(ClipFile.Sequence, 2, i => i == 0 ? first : second);
        if (_clip.Frames.Length != 2 || _clip.Frames[0].Pixels.Span[0] != 0)
            throw new InvalidOperationException("Transparent sequence");
        var good = _clip;
        try
        {
            ImportClip(ClipFile.Append, 2, i => i == 0 ? first : EncodePng(red, 12, 16));
            throw new InvalidOperationException("Accepted mixed frame sizes");
        }
        catch (InvalidDataException) { }
        if (_clip != good) throw new InvalidOperationException("Partial import");
        var (sheet, cols) = ExportClip();
        if (cols != 2) throw new InvalidOperationException("Sheet columns");
        ImportClip(ClipFile.Sheet, 1, _ => sheet);
        if (!_clip.Sheet(2).SequenceEqual(good.Sheet(2))) throw new InvalidOperationException("Animation PNG reload");
        InsertCel(true);
        EditRegion(p => p.Turn(PixelTurn.MirrorX));
        if (CurrentCel.Pixels.Span[15] != 0) throw new InvalidOperationException("Mirror frame");
        _duration.Value = 11;
        MoveCel(1);
        RemoveCel();
        ClipHistory(_past, _future);
        if (_celIndex != 2 || CurrentCel.Ticks != 11) throw new InvalidOperationException("Frame history");
        ClipHistory(_future, _past);
        if (_clip.Frames.Length != 2) throw new InvalidOperationException("Redo removal");
        _onion.ButtonPressed = true;
        TickAnimation(0.12);
        if (_previewIndex != 1) throw new InvalidOperationException("Frozen timeline");
        ApplyAnimation();
        if (SelectedObject?.Animation == null || !_play.ButtonPressed) throw new InvalidOperationException("Animation placement");
        var part = SelectedObject;
        _layerName.Text = "Flash";
        RenameLayer();
        RenderPreview();
        var before = _pixels.ToArray();
        _play.ButtonPressed = true;
        _elapsed = 0.12;
        RenderPreview();
        if (before.SequenceEqual(_pixels)) throw new InvalidOperationException("Frozen animation preview");
        OpenAnimation(true);
        RemoveCel();
        _clipWindow!.Hide();
        if (SelectedObject?.Animation?.Frames.Length != 2) throw new InvalidOperationException("Cancel changed animation");
        var template = Presets.Add("Flash", SelectedObject);
        var copy = new StadiumObjectLibrary(TeamEditorView.ModsDir).Entries.Single(p => p.Id == template).Place(false);
        Presets.Remove(template);
        if (copy.Animation?.Frames.Length != 2 || copy.Stands) throw new InvalidOperationException("Animation preset");
        DuplicateObject();
        _layers.Select(1, false);
        _layers.EmitSignal(ItemList.SignalName.MultiSelected, 1L, true);
        ToggleGroup();
        if (Members.Length != 2 || SelectedObject?.Group == null) throw new InvalidOperationException("Layer grouping");
        _groupName.Text = "Press";
        RenameGroup();
        if (_draft.Objects.Any(o => o.Group != "Press")) throw new InvalidOperationException("Rename group");
        int x = SelectedObject!.X;
        Replace(SelectedObject with { X = x + 20 });
        if (_draft.Objects[0].X != part.X + 20 || _draft.Objects[1].X != part.X + 32)
            throw new InvalidOperationException("Group translation");
        _lockLayer.EmitSignal(Button.SignalName.Pressed);
        var locked = SelectedObject!;
        RemoveObject();
        Replace(locked with { X = 0 });
        if (_draft.Objects.Any(o => !o.Locked) || SelectedObject != locked || _draft.Objects.Length != 2)
            throw new InvalidOperationException("Layer lock");
        _hideLayer.EmitSignal(Button.SignalName.Pressed);
        var hidden = StadiumChoice.Skin(_draft)!;
        if (_draft.Objects.Any(o => !o.Hidden) || hidden.StandPixel(locked.X + 2, locked.Y, 0x0F, 0x30) != 0x0F)
            throw new InvalidOperationException("Hidden layers");
        Restore(_undo, _redo);
        if (_draft.Objects.Any(o => o.Hidden || !o.Locked)) throw new InvalidOperationException("Layer undo");
        _lockLayer.EmitSignal(Button.SignalName.Pressed);
        DuplicateObject();
        if (_draft.Objects.Length != 4 || _draft.Objects[0].Group == SelectedObject?.Group)
            throw new InvalidOperationException("Independent copied group");
        Reorder(-1);
        if (_selectedObject >= 2) throw new InvalidOperationException("Group order");
        RemoveObject();
        Save();
        var file = new StadiumLibrary(TeamEditorView.ModsDir).Designs.Single(f => f.Id == _draft.Id);
        if (file.Objects.Length != 2 || file.Objects[0].Name != "Flash" || file.Objects[0].Animation?.Frames.Length != 2 ||
            file.Objects[0].Group == null) throw new InvalidOperationException("Stadium layer persistence");
        var skin = StadiumChoice.Skin(file)!;
        var placed = file.Objects[0];
        var colour = skin.StandPixel(placed.X + 1, placed.Y, 0x0F, 0x30);
        skin.ShowCloth(7);
        if (skin.StandPixel(placed.X + 1, placed.Y, 0x0F, 0x30) == colour)
            throw new InvalidOperationException("Animation missing from reloaded match skin");
        ToggleGroup();
        if (_draft.Objects.Any(o => o.Group != null)) throw new InvalidOperationException("Ungroup");
        SelectItem(0);
        Replace(SelectedObject! with { Animation = SelectedObject.Animation! with { Trigger = ClipTrigger.AwayGoal } });
        _sceneEvent.Selected = 1;
        StartScene();
        byte At() => PreviewSkin().StandPixel(placed.X + 1, placed.Y, 0x0F, 0x30);
        if (At() != 0x0F) throw new InvalidOperationException("Wrong team triggered clip");
        _sceneEvent.Selected = 2;
        StartScene();
        if (At() == 0x0F) throw new InvalidOperationException("Missing away goal clip");
        StopScene();
        PlacePicture(new StadiumPicture(16, 12, red), false);
        OpenAnimation(true);
        InsertCel(true);
        ApplyAnimation();
        if (SelectedObject?.Animation?.Frames.Length != 2 || SelectedObject.Picture != null)
            throw new InvalidOperationException("Animate PNG");
        Restore(_undo, _redo);
        if (SelectedObject?.Picture == null) throw new InvalidOperationException("Animate PNG undo");
        GD.Print("KUNIO SMOKE LAYERS grouping, move, lock, hide, copy, order, delete, undo and reload OK");
        GD.Print("KUNIO SMOKE ANIMATION PNG sequence, sheet, rejection, timing, mirror, history, cancel, library and match skin OK");
    }
}
