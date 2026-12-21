using System;
using System.Buffers.Binary;
using System.IO;
using Godot;
using Kunio.Client.Boot;
using Kunio.Game.Content.Packs;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private int MapWidth => Stands ? StadiumFile.StandWidth : StadiumFile.PitchWidth;
    private int MapHeight => Stands ? StadiumFile.StandHeight : StadiumFile.PitchHeight;

    private void PngButton(Node parent, bool save)
    {
        string label = save ? L("Экспорт PNG", "Export PNG") : L("Импорт PNG", "Import PNG");
        var dialog = new FileDialog
        {
            Access = FileDialog.AccessEnum.Filesystem, Filters = new[] { "*.png ; PNG" },
            FileMode = save ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile
        };
        AddChild(dialog);
        dialog.FileSelected += path => Try(() =>
        {
            if (save)
            {
                if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("PNG");
                File.WriteAllBytes(path, ExportPaint());
                Message(L("Слой сохранён в ", "Paint saved to ") + path);
            }
            else
            {
                if (new FileInfo(path).Length > MaxPng) throw new InvalidDataException("PNG > 4 MiB");
                ImportPaint(File.ReadAllBytes(path));
            }
        });
        AddButton(parent, label, () =>
        {
            dialog.Title = label + $"   {MapWidth} × {MapHeight}";
            if (save) dialog.CurrentFile = Stands ? "stands.png" : "pitch.png";
            dialog.PopupCenteredRatio(0.75f);
        }).TooltipText = L("Только рисунок на прозрачном фоне. Импорт заменяет слой.",
            "Only your paint on a transparent background. Import replaces this layer.");
    }

    private const int MaxPng = 4 * 1024 * 1024;

    private void ImportPaint(byte[] bytes)
    {
        int width = MapWidth, height = MapHeight;
        using var image = new Image();
        if (bytes.Length is < 33 or > MaxPng || BinaryPrimitives.ReadUInt64BigEndian(bytes) != 0x89504E470D0A1A0AUL ||
            BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(16)) != width ||
            BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(20)) != height ||
            image.LoadPngFromBuffer(bytes) != Error.Ok || image.GetWidth() != width || image.GetHeight() != height)
            throw new InvalidDataException(L("Нужен PNG ", "Expected PNG ") + $"{width} × {height}");
        image.Convert(Image.Format.Rgba8);
        var rgba = image.GetData();
        var palette = KunioSession.Palette!;
        var pixels = new byte[width * height];
        for (int i = 0; i < pixels.Length; i++)
        {
            int p = i * 4;
            if (rgba[p + 3] < 128 || (Stands && StadiumSkin.Scoreboard(i % width, i / width))) continue;
            int best = int.MaxValue;
            for (int k = 0; k < 64; k++)
            {
                int r = rgba[p] - palette[k * 3], g = rgba[p + 1] - palette[k * 3 + 1], b = rgba[p + 2] - palette[k * 3 + 2];
                int distance = r * r + g * g + b * b;
                if (distance >= best) continue;
                best = distance;
                pixels[i] = (byte)(k + 1);
                if (distance == 0) break;
            }
        }
        Snapshot();
        pixels.CopyTo(Paint, 0);
        Edit();
    }

    private byte[] ExportPaint()
    {
        var pixels = Paint;
        var rgba = new byte[pixels.Length * 4];
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i] == 0) continue;
            Array.Copy(KunioSession.Palette!, 3 * (pixels[i] - 1), rgba, 4 * i, 3);
            rgba[4 * i + 3] = 255;
        }
        using var image = Image.CreateFromData(MapWidth, MapHeight, false, Image.Format.Rgba8, rgba);
        return image.SavePngToBuffer();
    }
}
