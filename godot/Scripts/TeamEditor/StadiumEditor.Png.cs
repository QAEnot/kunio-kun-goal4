using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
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

    private Button _addPng = null!;
    private HBoxContainer _pictureTools = null!;
    private readonly CheckBox _keepRatio = new() { ButtonPressed = true };

    private void BuildPictureTools(Node addRow)
    {
        bool replacing = false;
        var dialog = new FileDialog
        {
            Access = FileDialog.AccessEnum.Filesystem, Filters = new[] { "*.png ; PNG" },
            FileMode = FileDialog.FileModeEnum.OpenFile
        };
        AddChild(dialog);
        dialog.FileSelected += path => Try(() =>
        {
            if (new FileInfo(path).Length > MaxPng) throw new InvalidDataException("PNG > 4 MiB");
            ImportPicture(File.ReadAllBytes(path), replacing, Path.GetFileNameWithoutExtension(path));
        });
        void OpenDialog(bool replace)
        {
            replacing = replace;
            dialog.Title = replace ? L("Заменить изображение", "Replace picture") : L("Добавить объект PNG", "Add PNG object");
            dialog.PopupCenteredRatio(0.75f);
        }
        _addPng = AddButton(addRow, "+ PNG…", () => OpenDialog(false));
        _addPng.TooltipText = L("Добавить картинку как отдельный объект", "Add a picture as an independent object");
        _pictureTools = Row(_properties, _keepRatio);
        _keepRatio.Text = L("Пропорции", "Keep ratio");
        _keepRatio.TooltipText = L("Сохранять пропорции при перетаскивании угла", "Keep aspect ratio when dragging the corner");
        AddButton(_pictureTools, "1:1", () =>
        {
            if (SelectedObject is not { Picture: { } source } item) return;
            Replace(item with { Width = source.Width, Height = source.Height,
                X = Math.Min(item.X, MapWidth - source.Width), Y = Math.Min(item.Y, MapHeight - source.Height) });
            SyncBounds();
        }).TooltipText = L("Вернуть размер после импорта", "Restore imported dimensions");
        AddButton(_pictureTools, L("Заменить…", "Replace…"), () => OpenDialog(true));
    }

    private static Vector2I FitSize(int width, int height, int maxWidth, int maxHeight)
    {
        double scale = Math.Min((double)maxWidth / width, (double)maxHeight / height);
        return new Vector2I(Math.Clamp((int)Math.Round(width * scale), 1, maxWidth),
            Math.Clamp((int)Math.Round(height * scale), 1, maxHeight));
    }

    private void ImportPicture(byte[] bytes, bool replacing, string name = "PNG")
    {
        var picture = DecodePicture(bytes);
        PlacePicture(picture, replacing);
        try
        {
            var entry = Pictures.Add(name, picture);
            Message(L("В библиотеке   •   ", "In library   •   ") + entry.Name);
        }
        catch (Exception e) when (StadiumLibrary.FileError(e))
        {
            Message(L("PNG размещён. Ошибка библиотеки — ", "PNG placed. Library error — ") + e.Message);
        }
    }

    private StadiumPicture DecodePicture(byte[] bytes)
    {
        var (size, pixels) = DecodePng(bytes, false);
        if (!Array.Exists(pixels, p => p != 0))
            throw new InvalidDataException(L("На картинке нет видимых пикселей.", "No visible pixels in this image."));
        return new StadiumPicture(size.X, size.Y, pixels);
    }

    private void PlacePicture(StadiumPicture source, bool replacing)
    {
        var picture = source.FitInside(MapWidth, MapHeight);
        var size = new Vector2I(picture.Width, picture.Height);
        if (replacing)
        {
            if (SelectedObject is not { Picture: not null } current) return;
            Replace(current with { Picture = picture });
            RefreshObjects();
        }
        else
        {
            // Leave room to grab the handle and keep the first placement clear of the scoreboard.
            var bounds = FitSize(size.X, size.Y, Math.Min(size.X, MapWidth / 2), Math.Min(size.Y, MapHeight / 2));
            int x = ((Stands ? 288 : MapWidth) - bounds.X) / 2;
            int y = ((Stands ? 144 : MapHeight) - bounds.Y) / 2;
            Append(new StadiumObject(StadiumObjectKind.Picture, Stands, x, y, bounds.X, bounds.Y, 1, 1)
                { Picture = picture });
        }
        Message($"PNG   {size.X} × {size.Y}   •   " + L("Палитра NES", "NES palette"));
    }

    private void ImportPaint(byte[] bytes)
    {
        var (_, pixels) = DecodePng(bytes, true);
        Snapshot();
        pixels.CopyTo(Paint, 0);
        Edit();
    }

    private (Vector2I Size, byte[] Pixels) DecodePng(byte[] bytes, bool paint, bool template = false, bool fanSheet = false, bool animation = false)
    {
        using var image = new Image();
        if (bytes.Length is < 33 or > MaxPng || BinaryPrimitives.ReadUInt64BigEndian(bytes) != 0x89504E470D0A1A0AUL ||
            BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(8)) != 13 || !bytes.AsSpan(12, 4).SequenceEqual("IHDR"u8))
            throw new InvalidDataException(L("Некорректный PNG", "Invalid PNG"));
        int width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16));
        int height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20));
        if (fanSheet && (width < 12 || height < 14 || width % 12 != 0 || height % 14 != 0 ||
            (long)width * height > StadiumCrowd.Limit * 168))
            throw new InvalidDataException(L("Нужен PNG из 1–12 кадров по 12 × 14 без отступов.",
                "Expected a PNG grid of 1–12 frames, 12 × 14 each, no gaps."));
        if (template && !paint && (width != StadiumSkin.AtlasWidth || height != StadiumSkin.AtlasHeight))
            throw new InvalidDataException(L("Нужен PNG 512 × 128", "Expected PNG 512 × 128"));
        if (paint && (width != MapWidth || height != MapHeight))
            throw new InvalidDataException(L("Нужен PNG ", "Expected PNG ") + $"{MapWidth} × {MapHeight}");
        if (width is < 1 or > 4096 || height is < 1 or > 4096)
            throw new InvalidDataException(L("Размер PNG до 4096 × 4096", "Maximum PNG dimensions 4096 × 4096"));
        if (animation && (long)width * height > StadiumAnimation.MaxPixels)
            throw new InvalidDataException(L("Слишком большой лист кадров", "Animation sheet too large"));
        if (image.LoadPngFromBuffer(bytes) != Error.Ok || image.GetWidth() != width || image.GetHeight() != height)
            throw new InvalidDataException(L("Не удалось прочитать PNG", "Could not read PNG"));
        // Keep a single reusable source regardless of which background is open.
        if (!animation && (width > StadiumFile.PitchWidth || height > StadiumFile.PitchHeight))
        {
            var size = FitSize(width, height, StadiumFile.PitchWidth, StadiumFile.PitchHeight);
            width = size.X;
            height = size.Y;
            image.Resize(width, height, Image.Interpolation.Nearest);
        }
        image.Convert(Image.Format.Rgba8);
        var rgba = image.GetData();
        var palette = KunioSession.Palette!;
        var pixels = new byte[width * height];
        ReadOnlySpan<byte> original = template ? (paint ? Map.OriginalStands : Map.Atlas) : default;
        for (int i = 0; i < pixels.Length; i++)
        {
            int p = i * 4;
            if (rgba[p + 3] < 128 || (paint && Stands && StadiumSkin.Scoreboard(i % width, i / width))) continue;
            if (template && rgba.AsSpan(p, 3).SequenceEqual(palette.AsSpan(original[i] * 3, 3))) continue;
            pixels[i] = StadiumChoice.Nearest(palette, rgba[p], rgba[p + 1], rgba[p + 2]);
        }
        return (new Vector2I(width, height), pixels);
    }

    // The smoke uses a private, transparent 16 × 12 test logo. No file or texture is needed at match load.
    private void SmokePicture()
    {
        using var source = Image.CreateEmpty(16, 12, false, Image.Format.Rgba8);
        source.Fill(Colors.Transparent);
        for (int y = 0; y < 12; y++)
        for (int x = 0; x < 16; x++)
        {
            int u = x - (5 - Math.Min(y, 11 - y));
            if (u is >= 0 and < 4) source.SetPixel(x, y, NesColour(0x29));
            if (u is >= 6 and < 10) source.SetPixel(x, y, NesColour(0x2B));
        }
        byte[] bytes = source.SavePngToBuffer();
        var paint = Paint.ToArray();
        ImportPicture(bytes, false);
        Array.Clear(bytes);
        var item = SelectedObject!;
        if (item.Picture is not { Width: 16, Height: 12 } pic || pic.Pixels.Span[0] != 0 ||
            pic.Pixels.Span[6] == 0 || !paint.SequenceEqual(Paint))
            throw new InvalidOperationException("PNG transparency or paint");
        _canvas.SmokeDrag(new(item.X + 16, item.Y + 12), new(16, 4));
        if (SelectedObject is not { Width: 32, Height: 24 }) throw new InvalidOperationException("PNG aspect ratio");
        _canvas.SmokeDrag(new(item.X + 6, item.Y + 4), new(264 - item.X, 156 - item.Y));
        if (SelectedObject is not { X: 264, Y: 156 }) throw new InvalidOperationException("PNG placement");
        source.Fill(Colors.White);
        ImportPicture(source.SavePngToBuffer(), true);
        if (SelectedObject!.Picture!.Pixels.Span[0] == 0) throw new InvalidOperationException("PNG replace");
        Restore(_undo, _redo);
        if (SelectedObject!.Picture != pic) throw new InvalidOperationException("PNG undo");
        Replace(SelectedObject! with { Width = 24, Height = 18, Y = 159 });
        DuplicateObject();
        Replace(SelectedObject! with { X = 480, Y = 159 });
        source.Fill(Colors.Transparent);
        try { ImportPicture(source.SavePngToBuffer(), false); throw new InvalidOperationException("Blank PNG accepted"); }
        catch (InvalidDataException) { }
    }

    private byte[] ExportPaint() => EncodePng(Paint, MapWidth, MapHeight);

    private static byte[] EncodePng(ReadOnlySpan<byte> pixels, int width, int height)
    {
        var rgba = new byte[pixels.Length * 4];
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i] == 0) continue;
            Array.Copy(KunioSession.Palette!, 3 * (pixels[i] - 1), rgba, 4 * i, 3);
            rgba[4 * i + 3] = 255;
        }
        using var image = Image.CreateFromData(width, height, false, Image.Format.Rgba8, rgba);
        return image.SavePngToBuffer();
    }
}
