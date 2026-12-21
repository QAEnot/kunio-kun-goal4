using System;
using System.IO;
using Godot;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private void SheetButton(Node row, bool save)
    {
        var dialog = new FileDialog
        {
            Access = FileDialog.AccessEnum.Filesystem, Filters = new[] { "*.png ; PNG" },
            FileMode = save ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile
        };
        AddChild(dialog);
        dialog.FileSelected += path => Try(() =>
        {
            if (SelectedObject?.Crowd == null) return;
            if (save)
            {
                if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("PNG");
                File.WriteAllBytes(path, ExportFanSheet());
                Message(L("Лист кадров сохранён в ", "Sheet saved to ") + path);
                return;
            }
            if (new FileInfo(path).Length > MaxPng) throw new InvalidDataException("PNG > 4 MiB");
            ImportFanSheet(File.ReadAllBytes(path));
            Message(L("Загружено кадров ", "Frames imported ") + Frames.Length);
        });
        string label = save ? L("Экспорт PNG", "Export PNG") : L("Импорт PNG", "Import PNG");
        AddButton(row, label, () =>
        {
            dialog.Title = label + "   •   " + _reaction.Text + "   •   12 × 14";
            if (save) dialog.CurrentFile = $"fans-{(StadiumSkin.Reaction)_reaction.Selected}.png";
            dialog.PopupCenteredRatio(0.75f);
        }).TooltipText = save ? L("Все кадры этой реакции в один ряд", "All frames of this reaction in one row") :
            L("Заменить эту реакцию. От 1 до 12 кадров 12×14, слева направо, сверху вниз.",
                "Replace this reaction. 1–12 frames, 12×14 each, left to right, top to bottom.");
    }

    private byte[] ExportFanSheet()
    {
        var sheet = SelectedObject!.FanSheet(_reaction.Selected);
        return EncodePng(sheet.Pixels.Span, sheet.Width, sheet.Height);
    }

    private void ImportFanSheet(byte[] bytes)
    {
        var (size, pixels) = DecodePng(bytes, false, fanSheet: true);
        FanFrame[] frames;
        try { frames = SelectedObject!.ReadFanSheet(_reaction.Selected, new StadiumPicture(size.X, size.Y, pixels)); }
        catch (InvalidDataException)
        {
            throw new InvalidDataException(L("В листе есть полностью прозрачный кадр.", "The sheet contains an empty frame."));
        }
        _frameIndex = 0;
        SetFrames(frames);
        _fanPlay.ButtonPressed = true;
    }

    private void SmokeFanSheet()
    {
        byte[] sheet = ExportFanSheet();
        if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } dir)
        {
            var sample = SelectedObject! with { Crowd = StadiumCrowd.Default(), Primary = 0x13, Secondary = 0x31 };
            foreach (var reaction in Enum.GetValues<StadiumSkin.Reaction>())
            {
                var clip = sample.FanSheet((int)reaction);
                File.WriteAllBytes(Path.Combine(dir, $"fans-{reaction.ToString().ToLowerInvariant()}.png"),
                    EncodePng(clip.Pixels.Span, clip.Width, clip.Height));
            }
        }
        ImportFanSheet(sheet);
        if (Frames[0].Source == null || Frames[0].Ticks != 7 || !ExportFanSheet().AsSpan().SequenceEqual(sheet))
            throw new InvalidOperationException("Fan sheet PNG round trip");
        using var invalid = Image.CreateEmpty(13, 14, false, Image.Format.Rgba8);
        try { ImportFanSheet(invalid.SavePngToBuffer()); throw new InvalidOperationException("Invalid sheet accepted"); }
        catch (InvalidDataException) { }
        Restore(_undo, _redo);
        if (Frames[0].Source != null || Frames[0].Paint == null) throw new InvalidOperationException("Fan sheet undo");
        GD.Print("KUNIO SMOKE FAN SHEET PNG export, import, timing, rejection and undo OK");
    }
}
