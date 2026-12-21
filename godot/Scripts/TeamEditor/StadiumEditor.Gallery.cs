using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private StadiumPictureLibrary? _pictures;
    private StadiumPictureLibrary Pictures => _pictures ??= new StadiumPictureLibrary(TeamEditorView.ModsDir);
    private Window? _gallery;
    private Button _collectPicture = null!, _insert = null!, _swap = null!, _rename = null!, _removePicture = null!;
    private LineEdit _search = null!, _pictureName = null!;
    private Label _galleryStatus = null!;
    private ItemList _thumbnails = null!;
    private readonly Dictionary<Guid, ImageTexture> _icons = new();
    private readonly List<StadiumPictureEntry> _results = new();
    private StadiumPictureEntry? _picked;
    private const int ThumbWidth = 128, ThumbHeight = 76;

    private void BuildGalleryButtons()
    {
        var row = Row(_objects);
        AddButton(row, L("Библиотека PNG", "PNG library"), () => OpenGallery());
        _collectPicture = AddButton(row, L("В библиотеку", "Add to library"), () => Try(() =>
        {
            if (SelectedObject?.Picture is not { } source) return;
            var saved = Pictures.Add(_name.Text.Trim().Length == 0 ? "PNG" : _name.Text.Trim(), source);
            OpenGallery(saved.Id);
        }));
        _collectPicture.TooltipText = L("Сохранить выбранную картинку для других стадионов",
            "Save the selected picture for other stadiums");
    }

    private void BuildGallery()
    {
        var window = new Window
        {
            Title = L("Библиотека изображений", "Picture library"), Visible = false, Exclusive = true,
            Transient = true, Theme = EditorTheme.Build()
        };
        _gallery = window;
        AddChild(window);
        window.CloseRequested += window.Hide;
        window.WindowInput += e =>
        {
            if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) window.Hide();
        };
        var bg = new ColorRect { Color = EditorTheme.Panel };
        window.AddChild(bg);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var content = new VBoxContainer();
        bg.AddChild(content);
        content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 12);
        var files = new FileDialog
        {
            Title = L("Добавить изображения", "Add pictures"), Access = FileDialog.AccessEnum.Filesystem,
            FileMode = FileDialog.FileModeEnum.OpenFiles, Filters = new[] { "*.png ; PNG" }
        };
        window.AddChild(files);
        files.FilesSelected += ImportToGallery;
        _search = new LineEdit { PlaceholderText = L("Поиск по названию", "Search by name"),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, ClearButtonEnabled = true };
        _search.TextChanged += _ => ShowPictures(_picked?.Id);
        AddButton(Row(content, _search), L("+ Добавить PNG…", "+ Add PNG…"), () => files.PopupCenteredRatio(0.85f));

        _thumbnails = new ItemList
        {
            IconMode = ItemList.IconModeEnum.Top, MaxColumns = 0, FixedColumnWidth = ThumbWidth + 18,
            FixedIconSize = new Vector2I(ThumbWidth, ThumbHeight), MaxTextLines = 2,
            SizeFlagsVertical = SizeFlags.ExpandFill, TextureFilter = TextureFilterEnum.Nearest
        };
        _thumbnails.ItemSelected += i => PickPicture(_results[(int)i]);
        _thumbnails.ItemActivated += i => { PickPicture(_results[(int)i]); UsePicture(false); };
        content.AddChild(_thumbnails);
        _pictureName = new LineEdit { MaxLength = StadiumPictureLibrary.MaxName, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var edit = Row(content, _pictureName);
        _rename = AddButton(edit, L("Переименовать", "Rename"), RenamePicture);
        _pictureName.TextSubmitted += _ => RenamePicture();
        var confirm = new ConfirmationDialog { Title = L("Удалить из библиотеки", "Remove from library") };
        window.AddChild(confirm);
        confirm.Confirmed += RemovePicture;
        _removePicture = AddButton(edit, L("Удалить…", "Remove…"), () =>
        {
            if (_picked == null) return;
            confirm.DialogText = L($"Удалить «{_picked.Name}» из библиотеки?\nКопии на стадионах сохранятся.",
                $"Remove “{_picked.Name}” from the library?\nCopies in stadiums will remain.");
            confirm.PopupCentered();
        });
        _galleryStatus = new Label { ClipText = true };
        content.AddChild(_galleryStatus);
        var actions = Row(content);
        _insert = AddButton(actions, L("Разместить", "Place"), () => UsePicture(false));
        _swap = AddButton(actions, L("Заменить выбранный PNG", "Replace selected PNG"), () => UsePicture(true));
        actions.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        AddButton(actions, L("Закрыть", "Close"), window.Hide);
    }

    private void OpenGallery(Guid? select = null, bool toBoard = false)
    {
        if (_gallery == null) BuildGallery();
        _toBoard = toBoard;
        _insert.Text = toBoard ? L("Добавить слайд", "Add slide") : L("Разместить", "Place");
        _swap.Visible = !toBoard;
        _search.Text = "";
        ShowPictures(select);
        if (Pictures.Errors.Count > 0) GalleryMessage(string.Join("\n", Pictures.Errors));
        _gallery!.PopupCenteredClamped(new Vector2I(820, 540), 0.96f);
    }

    private void GalleryMessage(string text) => _galleryStatus.TooltipText = _galleryStatus.Text = text;

    private void GalleryAction(Action action)
    {
        try { action(); }
        catch (Exception e) when (StadiumLibrary.FileError(e)) { GalleryMessage(e.Message); }
    }

    private void ImportToGallery(string[] paths)
    {
        var errors = new List<string>();
        Guid? select = null;
        foreach (string path in paths)
        {
            try
            {
                if (new FileInfo(path).Length > MaxPng) throw new InvalidDataException("PNG > 4 MiB");
                var picture = DecodePicture(File.ReadAllBytes(path));
                select = Pictures.Add(Path.GetFileNameWithoutExtension(path), picture).Id;
            }
            catch (Exception e) when (StadiumLibrary.FileError(e)) { errors.Add(Path.GetFileName(path) + " — " + e.Message); }
        }
        _search.Text = "";
        ShowPictures(select);
        if (errors.Count > 0) GalleryMessage(string.Join("\n", errors));
    }

    private void ShowPictures(Guid? select = null)
    {
        _thumbnails.Clear();
        _results.Clear();
        string query = _search.Text.Trim();
        foreach (var item in Pictures.Entries)
        {
            if (!item.Name.Contains(query, StringComparison.OrdinalIgnoreCase)) continue;
            _results.Add(item);
            if (!_icons.TryGetValue(item.Id, out var icon)) _icons[item.Id] = icon = Thumbnail(item.Picture);
            int i = _thumbnails.AddItem(item.Name, icon);
            _thumbnails.SetItemTooltip(i, $"{item.Name}   •   {item.Picture.Width} × {item.Picture.Height}");
        }
        int index = Math.Max(0, _results.FindIndex(entry => entry.Id == select));
        if (_results.Count > 0)
        {
            _thumbnails.Select(index);
            _thumbnails.EnsureCurrentIsVisible();
        }
        PickPicture(_results.ElementAtOrDefault(index));
    }

    private void PickPicture(StadiumPictureEntry? item)
    {
        _picked = item;
        _pictureName.Text = item?.Name ?? "";
        _pictureName.Editable = item != null;
        _rename.Disabled = _removePicture.Disabled = item == null;
        _insert.Disabled = item == null || (!_toBoard && _draft.Objects.Length >= StadiumFile.MaxObjects);
        _swap.Disabled = item == null || SelectedObject?.Picture == null || !_properties.Visible;
        GalleryMessage(item == null
            ? (_search.Text.Length == 0 ? L("Добавьте PNG или сохраните картинку со стадиона.", "Add PNG files or save a picture from a stadium.")
                : L("Ничего не найдено", "No matches"))
            : $"{item.Picture.Width} × {item.Picture.Height}   •   " + (_toBoard
                ? L("Слайд сохранится в баннере. Максимум 256 × 96.", "The slide is embedded at up to 256 × 96.")
                : L("При размещении в стадион сохраняется копия.", "Placing a picture embeds a copy in the stadium.")));
    }

    private void RemovePicture() => GalleryAction(() =>
    {
        if (_picked == null) return;
        Pictures.Remove(_picked.Id);
        _icons.Remove(_picked.Id);
        ShowPictures();
    });

    private void RenamePicture() => GalleryAction(() =>
    {
        if (_picked == null) return;
        var renamed = Pictures.Rename(_picked.Id, _pictureName.Text);
        _search.Text = "";
        ShowPictures(renamed.Id);
    });

    private void UsePicture(bool replace) => GalleryAction(() =>
    {
        if (_picked == null || (replace ? _swap.Disabled : _insert.Disabled)) return;
        if (_toBoard)
            AddSlide(new StadiumSlide("", Picture: _picked.Picture.FitInside(StadiumSlide.MaxWidth, StadiumSlide.MaxHeight)));
        else PlacePicture(_picked.Picture, replace);
        _gallery!.Hide();
    });

    // Runs only in TeamEditorSmoke's temporary mods directory, after saving the first design.
    private void SmokeGallery()
    {
        _pictures = new StadiumPictureLibrary(TeamEditorView.ModsDir);
        if (Pictures.Entries.Count != 2) throw new InvalidOperationException("PNG library import");
        var first = Pictures.Entries.Single(entry => entry.Picture.Pixels.Span[0] == 0);
        OpenGallery(first.Id);
        _pictureName.Text = "Логотип";
        RenamePicture();
        _search.Text = "лого";
        ShowPictures();
        if (_results.Count != 1 || _picked?.Id != first.Id || _thumbnails.ItemCount != 1)
            throw new InvalidOperationException("PNG gallery search");
        UsePicture(true);
        if (SelectedObject?.Picture != first.Picture || SelectedObject.X != 480)
            throw new InvalidOperationException("PNG gallery replacement");

        _layer.Selected = 0;
        Open(NewFile());
        OpenGallery(first.Id);
        UsePicture(false);
        if (_draft.Objects.Length != 1 || SelectedObject is not { Stands: false, Picture: not null })
            throw new InvalidOperationException("PNG gallery placement");
        Save();
        OpenGallery(first.Id);
        RemovePicture();
        _gallery!.Hide();
        var library = new StadiumLibrary(TeamEditorView.ModsDir);
        if (new StadiumPictureLibrary(TeamEditorView.ModsDir).Entries.Count != 1 || library.Designs.Count != 2 ||
            !library.Designs.All(d => d.Objects.Any(o => o.Picture != null &&
                o.Picture.Pixels.Span.SequenceEqual(first.Picture.Pixels.Span))))
            throw new InvalidOperationException("PNG gallery removal changed stadiums");
        // A bad file in a batch must not mask later valid files or mutate the active draft.
        string root = TeamEditorView.ModsDir;
        string bad = Path.Combine(root, "bad.png"), good = Path.Combine(root, "wide.png");
        using var sample = Image.CreateEmpty(720, 120, false, Image.Format.Rgba8);
        sample.Fill(Colors.Red);
        File.WriteAllBytes(bad, new byte[8]);
        File.WriteAllBytes(good, sample.SavePngToBuffer());
        ImportToGallery(new[] { bad, good, good });
        if (_results.Count != 2 || !_galleryStatus.Text.Contains("bad.png") ||
            _picked?.Picture.Width != 720 || _draft.Objects.Length != 1)
            throw new InvalidOperationException("PNG gallery batch");
        _layer.Selected = 1;
        LayerChanged();
        OpenGallery(_picked.Id);
        UsePicture(false);
        if (SelectedObject?.Picture is not { Width: 512, Height: 85 } || _picked.Picture.Width != 720)
            throw new InvalidOperationException("PNG gallery sizing");
        GD.Print("KUNIO SMOKE STADIUM GALLERY batch, search, rename, replace, reuse, resizing and independent deletion OK");
    }

    private static ImageTexture Thumbnail(StadiumPicture picture)
    {
        var bounds = FitSize(picture.Width, picture.Height, ThumbWidth, ThumbHeight);
        var data = new byte[ThumbWidth * ThumbHeight * 3];
        var palette = KunioSession.Palette!;
        for (int y = 0; y < ThumbHeight; y++)
        for (int x = 0; x < ThumbWidth; x++)
        {
            int u = x - (ThumbWidth - bounds.X) / 2, v = y - (ThumbHeight - bounds.Y) / 2;
            int dest = (y * ThumbWidth + x) * 3;
            byte ink = (uint)u < bounds.X && (uint)v < bounds.Y ?
                picture.Pixels.Span[v * picture.Height / bounds.Y * picture.Width + u * picture.Width / bounds.X] : (byte)0;
            if (ink == 0) data.AsSpan(dest, 3).Fill(((x / 8 + y / 8) & 1) == 0 ? (byte)48 : (byte)64);
            else Array.Copy(palette, (ink - 1) * 3, data, dest, 3);
        }
        using var image = Image.CreateFromData(ThumbWidth, ThumbHeight, false, Image.Format.Rgb8, data);
        return ImageTexture.CreateFromImage(image);
    }
}
