using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Boot;
using Kunio.Client.Video;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private Window? _browser;
    private VBoxContainer _shelf = null!;
    private ItemList _cards = null!;
    private LineEdit _query = null!;
    private Label _total = null!, _stadiumTitle = null!, _byline = null!, _facts = null!, _musicTitle = null!;
    private TextEdit _story = null!;
    private Button _chooseDesign = null!, _hear = null!, _pauseMotion = null!;
    private TextureRect _screen = null!;
    private OptionButton _mapChoice = null!, _eventChoice = null!;
    private StadiumArchive? _package;
    private StadiumFile? _highlight, _unsaved;
    private StadiumSkin? _motion;
    private MusicTrack? _song;
    private bool _listening;
    private double _clock;
    private readonly List<StadiumFile> _stadiumResults = new();
    private readonly Dictionary<Guid, ImageTexture> _covers = new();
    private int _nextCover;
    private byte[] _frame = Array.Empty<byte>(), _frameRgb = Array.Empty<byte>();

    private void BuildBrowser()
    {
        var window = _browser = new Window
        {
            Visible = false, Exclusive = true, Transient = true, Theme = EditorTheme.Build(),
            MinSize = new Vector2I(800, 548)
        };
        AddChild(window);
        window.CloseRequested += window.Hide;
        window.WindowInput += e =>
        {
            if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) window.Hide();
        };
        window.VisibilityChanged += () => { if (!window.Visible) ClearBrowser(); };
        TreeExiting += StopTrackPreview;
        var bg = new ColorRect { Color = EditorTheme.Background };
        window.AddChild(bg);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var body = new HBoxContainer();
        bg.AddChild(body);
        body.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 14);
        body.AddThemeConstantOverride("separation", 16);

        _shelf = new VBoxContainer { CustomMinimumSize = new Vector2(232, 0) };
        body.AddChild(_shelf);
        _query = new LineEdit { PlaceholderText = L("Название, автор, текст", "Title, author, text"), ClearButtonEnabled = true };
        _shelf.AddChild(_query);
        _query.TextChanged += _ => FilterBrowser(_highlight?.Id);
        _cards = new ItemList
        {
            IconMode = ItemList.IconModeEnum.Top, MaxColumns = 1, FixedColumnWidth = 202,
            FixedIconSize = new Vector2I(192, 69), MaxTextLines = 2,
            SizeFlagsVertical = SizeFlags.ExpandFill, TextureFilter = TextureFilterEnum.Nearest
        };
        _cards.AddThemeConstantOverride("v_separation", 10);
        _cards.ItemSelected += i => Highlight(_stadiumResults[(int)i]);
        _cards.ItemActivated += i => { Highlight(_stadiumResults[(int)i]); ChooseDesign(); };
        _shelf.AddChild(_cards);
        _shelf.AddChild(_total = new Label { Modulate = EditorTheme.Muted, ClipText = true });

        var detail = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        detail.AddThemeConstantOverride("separation", 7);
        body.AddChild(detail);
        detail.AddChild(_stadiumTitle = new Label { ClipText = true });
        _stadiumTitle.AddThemeFontSizeOverride("font_size", 24);
        detail.AddChild(_byline = new Label { ClipText = true, Modulate = EditorTheme.Muted });
        var panel = new ColorRect { Color = new Color("101524"), SizeFlagsVertical = SizeFlags.ExpandFill };
        detail.AddChild(panel);
        _screen = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.Nearest };
        panel.AddChild(_screen);
        _screen.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _mapChoice = Choice();
        _eventChoice = Choice();
        Options(_mapChoice, _ => ShowFrame(), L("Поле", "Pitch"), L("Трибуны", "Stands"));
        SceneOptions(_eventChoice, RestartMotion);
        var controls = Row(detail, _mapChoice, _eventChoice);
        _pauseMotion = AddButton(controls, L("Пауза", "Pause"), () =>
            _pauseMotion.Text = _pauseMotion.ButtonPressed ? L("Продолжить", "Resume") : L("Пауза", "Pause"));
        _pauseMotion.ToggleMode = true;
        _pauseMotion.CustomMinimumSize = new Vector2(124, 0);
        detail.AddChild(_facts = new Label { Modulate = EditorTheme.Muted, ClipText = true });
        _story = new TextEdit { Editable = false, WrapMode = TextEdit.LineWrappingMode.Boundary,
            CustomMinimumSize = new Vector2(0, 84) };
        detail.AddChild(_story);
        _musicTitle = new Label { ClipText = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _hear = AddButton(Row(detail, _musicTitle), L("Слушать", "Listen"), PreviewTrack);
        detail.AddChild(new HSeparator());
        var actions = Row(detail);
        _chooseDesign = AddButton(actions, "", ChooseDesign);
        _chooseDesign.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = EditorTheme.AccentDark,
            ContentMarginLeft = 18, ContentMarginRight = 18, CornerRadiusTopLeft = 5, CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5, CornerRadiusBottomRight = 5 });
        actions.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        AddButton(actions, L("Закрыть", "Close"), window.Hide);
    }

    internal void BrowseStadiums(StadiumArchive? archive = null, Guid? select = null)
    {
        StopSound();
        StopScene();
        StopCrowd();
        _play.ButtonPressed = false;
        if (_browser == null) BuildBrowser();
        _package = archive;
        _browser!.Title = archive == null ? L("Галерея стадионов", "Stadium gallery") : L("Просмотр ZIP", "ZIP preview");
        _shelf.Visible = archive == null;
        _mapChoice.Selected = _eventChoice.Selected = 0;
        if (archive == null)
        {
            _unsaved = _dirty || _files.Selected < 0 ? CurrentDesign() : null;
            _query.Text = "";
            FilterBrowser(select ?? _draft.Id);
        }
        else Highlight(archive.Preview());
        _browser.PopupCenteredClamped(new Vector2I(archive == null ? 1100 : 880, 710), 0.94f);
        if (archive == null) { _cards.EnsureCurrentIsVisible(); _query.GrabFocus(); }
    }

    private void ClearBrowser()
    {
        StopTrackPreview();
        _screen.Texture = null;
        _motion = null;
        _package = null;
        _highlight = _unsaved = null;
        _song = null;
        _cards.Clear();
        _stadiumResults.Clear();
        _covers.Clear();
        _frame = _frameRgb = Array.Empty<byte>();
    }

    private void FilterBrowser(Guid? select)
    {
        string query = _query.Text.Trim();
        _cards.Clear();
        _stadiumResults.Clear();
        _nextCover = 0;
        if (_unsaved?.Matches(query) == true) _stadiumResults.Add(_unsaved);
        foreach (var file in Designs)
            if (file.Id != _unsaved?.Id && file.Matches(query)) _stadiumResults.Add(file);
        foreach (var file in _stadiumResults)
        {
            string caption = (ReferenceEquals(file, _unsaved) ? L("Черновик • ", "Draft • ") : "") + file.Name;
            int index = _cards.AddItem(caption, _covers.GetValueOrDefault(file.Id));
            _cards.SetItemTooltip(index, caption + (file.Author == "" ? "" : "\n" + file.Author));
        }
        _total.Text = L($"Найдено • {_stadiumResults.Count}", $"Results • {_stadiumResults.Count}");
        int selected = Math.Max(0, _stadiumResults.FindIndex(f => f.Id == select));
        if (_stadiumResults.Count != 0)
        {
            _cards.Select(selected);
            _cards.EnsureCurrentIsVisible();
        }
        var next = _stadiumResults.ElementAtOrDefault(selected);
        if (next == null || !ReferenceEquals(_highlight, next)) Highlight(next);
    }

    private void Highlight(StadiumFile? file)
    {
        StopTrackPreview();
        _highlight = file;
        _song = null;
        _motion = null;
        _screen.Texture = null;
        _mapChoice.Disabled = _eventChoice.Disabled = _pauseMotion.Disabled = _chooseDesign.Disabled = file == null;
        _chooseDesign.Text = _package != null ? L("Импортировать…", "Import…") :
            ReferenceEquals(file, _unsaved) && file != null ? L("К черновику", "Back to draft") : L("Открыть в редакторе", "Open in editor");
        _stadiumTitle.TooltipText = _stadiumTitle.Text = file == null ? L("Ничего не найдено", "No results") :
            (string.IsNullOrWhiteSpace(file.Name) ? L("Без названия", "Untitled") : file.Name);
        _byline.TooltipText = _byline.Text = file == null ? "" : file.Author == "" ? L("Автор не указан", "No author listed") :
            L("Автор • ", "By • ") + file.Author;
        _story.Text = file?.Description ?? "";
        _story.ScrollVertical = 0;
        _story.PlaceholderText = file == null ? L("Измените запрос.", "Try another search.") :
            L("Описание не добавлено.", "No description yet.");
        _facts.Text = _musicTitle.TooltipText = _musicTitle.Text = "";
        _hear.Disabled = true;
        if (file == null) return;
        int animated = file.Objects.Count(o => o.Animation != null || o.Cloth != null || o.Effect != null ||
            o.Slides?.Length > 1 || o.Crowd?.Enabled == true);
        _facts.Text = L($"Слоёв • {file.Objects.Length}      С анимацией • {animated}",
            $"Layers • {file.Objects.Length}      Animated • {animated}");
        _song = _package?.Track ?? Soundtrack.Library.Tracks.GetValueOrDefault(file.Music);
        _musicTitle.TooltipText = _musicTitle.Text = _song != null ? $"{_song.Name}   •   {_song.Album}" :
            file.Music == "" ? L("Музыка • Как в игре", "Music • Game default") : L("Трек недоступен", "Missing track");
        _hear.Disabled = _song == null;
        RestartMotion();
    }

    private void ChooseDesign()
    {
        var selected = _highlight;
        var archive = _package;
        if (selected == null) return;
        bool draft = ReferenceEquals(selected, _unsaved);
        _browser!.Hide();
        if (archive != null) ConfirmArchive(archive);
        else if (!draft && selected.Id != _draft.Id) Switch(() => Open(selected.Copy()));
    }

    private void RestartMotion()
    {
        _pauseMotion.SetPressedNoSignal(false);
        _pauseMotion.Text = L("Пауза", "Pause");
        _clock = 0;
        _motion = StadiumChoice.Skin(_highlight);
        if (_motion != null) AnimateExample(_motion, null, 0, SceneTrigger(_eventChoice.Selected));
        ShowFrame();
    }

    private Image RenderBrowser(StadiumFile file, StadiumSkin skin, bool stands, FieldSurface? surface = null)
    {
        int width = stands ? StadiumFile.StandWidth : StadiumFile.PitchWidth;
        int height = stands ? StadiumFile.StandHeight : StadiumFile.PitchHeight;
        if (_frame.Length != width * height)
        {
            _frame = new byte[width * height];
            _frameRgb = new byte[_frame.Length * 3];
        }
        PreviewMap(surface ?? file.Weather?.Surface ?? FieldSurface.Ground).Render(skin, stands, _frame);
        new NesPalette(KunioSession.Palette!).ToRgb(_frame, _frameRgb);
        return Image.CreateFromData(width, height, false, Image.Format.Rgb8, _frameRgb);
    }

    private void ShowFrame()
    {
        if (_highlight == null || _motion == null) return;
        using var image = RenderBrowser(_highlight, _motion, _mapChoice.Selected == 1);
        if (_screen.Texture is ImageTexture texture && texture.GetWidth() == image.GetWidth()) texture.Update(image);
        else _screen.Texture = ImageTexture.CreateFromImage(image);
    }

    // Render one uncached thumbnail per frame, even when the collection contains many stadiums.
    private void NextCover()
    {
        while (_nextCover < _stadiumResults.Count)
        {
            int index = _nextCover++;
            var file = _stadiumResults[index];
            if (_covers.ContainsKey(file.Id)) continue;
            using var image = RenderBrowser(file, StadiumChoice.Skin(file, animate: false)!, false);
            image.Resize(192, 69, Image.Interpolation.Nearest);
            _cards.SetItemIcon(index, _covers[file.Id] = ImageTexture.CreateFromImage(image));
            break;
        }
    }

    private void TickBrowser(double delta)
    {
        if (_listening && MenuMusic.PreviewEnded) StopTrackPreview();
        NextCover();
        if (_pauseMotion.ButtonPressed || _motion == null) return;
        long before = (long)(_clock * 60);
        _clock += delta;
        long tick = (long)(_clock * 60);
        if (before == tick) return;
        if (AnimateExample(_motion, null, tick, SceneTrigger(_eventChoice.Selected)) || before / 60 != tick / 60)
            ShowFrame();
    }

    private void PreviewTrack()
    {
        if (_listening) { StopTrackPreview(); return; }
        if (_song == null) return;
        try
        {
            _listening = true;
            MenuMusic.Get(this).Play(0, _song.Id, _song, _package?.MusicBytes() ?? Soundtrack.Library.Read(_song));
            _hear.Text = L("Стоп", "Stop");
        }
        catch (Exception e) when (Soundtrack.Error(e))
        {
            StopTrackPreview();
            _musicTitle.TooltipText = _musicTitle.Text = e.Message;
        }
    }

    private void StopTrackPreview()
    {
        if (!_listening) return;
        _listening = false;
        MenuMusic.Stop();
        _hear.Text = L("Слушать", "Listen");
    }
}
