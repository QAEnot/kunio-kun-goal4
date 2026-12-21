using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Boot;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;

namespace Kunio.Client.TeamEditor;

/// <summary>Desktop library. Checking rows imports several subsongs, editing a row keeps its own draft.</summary>
public partial class MusicEditor : VBoxContainer
{
    private readonly LineEdit _filter = new() { ClearButtonEnabled = true };
    private readonly Tree _tree = new() { Columns = 2, HideRoot = true, SizeFlagsVertical = SizeFlags.ExpandFill };
    private readonly Label _message = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    private readonly Label _position = new() { CustomMinimumSize = new Vector2(70, 0) };
    private double _elapsed;
    private bool _previewing;
    private readonly LineEdit _name = new() { MaxLength = 100 }, _author = new() { MaxLength = 255 }, _album = new() { MaxLength = 255 };
    private readonly SpinBox _volume = new() { MaxValue = 100, Suffix = "%" };
    private readonly SpinBox _length = new() { MinValue = 1, MaxValue = 3600, Suffix = "s" };
    private readonly CheckBox _loop = new(), _visible = new(), _random = new();
    private readonly List<Song> _rows = new();
    private readonly List<TreeItem> _items = new();
    private readonly VBoxContainer _form = new();
    private readonly OptionButton _cue = new(), _choice = new() { FitToLongestItem = false, CustomMinimumSize = new Vector2(220, 0) };
    private readonly string[] _keys = { "title", "menu", "teams", "locker", "match", "goal", "break", "results", "win", "loss" };
    private FileDialog _dialog = null!;
    private Button _save = null!, _remove = null!, _cancel = null!;
    private Strings _text = null!;
    private int _at = -1;
    private NsfSource? _source;
    private bool _filling;
    private string L(string ru, string en) => _text.Language == "ru" ? ru : en;
    private MusicTrack? Selected => _at < 0 ? null : _rows[_at].Track;
    private bool Editable => _source != null || (Selected != null && Soundtrack.Library.Owned(Selected.Id));

    public void Build(Strings text)
    {
        _text = text;
        var toolbar = new HBoxContainer();
        AddChild(toolbar);
        ButtonOn(toolbar, L("+ Добавить NSF", "+ Add NSF"), () => _dialog.PopupCenteredRatio(0.75f));
        var folder = new FileDialog { FileMode = FileDialog.FileModeEnum.OpenDir, Access = FileDialog.AccessEnum.Filesystem,
            ShowHiddenFiles = true, Title = L("Импорт папки NSF с подпапками", "Import NSF folder including subfolders") };
        AddChild(folder);
        ButtonOn(toolbar, L("+ Папка NSF", "+ NSF folder"), () => folder.PopupCenteredRatio(0.75f));
        folder.DirSelected += path => Run(() =>
        {
            var result = NsfCollection.Import(path, Soundtrack.Library);
            ShowLibrary();
            _message.Text = L($"Добавлено {result.Added}. В раздевалку включены дорожки из M3U.",
                $"Added {result.Added}. Playlist tracks enabled in the locker room.");
            if (result.Errors.Count > 0) _message.Text += $"   ⚠ {result.Errors.Count}   {result.Errors[0]}";
        });
        _cancel = ButtonOn(toolbar, L("К библиотеке", "Back to library"), () => ShowLibrary());
        ButtonOn(toolbar, L("Слушать", "Play"), () => Run(Preview));
        ButtonOn(toolbar, L("Стоп", "Stop"), StopPreview);
        toolbar.AddChild(_position);
        _save = ButtonOn(toolbar, "", () => Run(SaveRows));
        _remove = ButtonOn(toolbar, L("Убрать из списка", "Remove from list"), () => Run(Remove));
        _dialog = new FileDialog { FileMode = FileDialog.FileModeEnum.OpenFile, Access = FileDialog.AccessEnum.Filesystem,
            Filters = new[] { "*.nsf ; NES Sound Format" }, Title = L("Открыть NSF", "Open NSF") };
        _dialog.FileSelected += path => Run(() => Import(path));
        AddChild(_dialog);

        var split = new HSplitContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SplitOffsets = new[] { 380 } };
        AddChild(split);
        _tree.CustomMinimumSize = new Vector2(240, 200);
        _tree.SetColumnExpand(0, false);
        _tree.SetColumnCustomMinimumWidth(0, 76);
        _tree.ItemSelected += () => { if (!_filling && _tree.GetSelected() is { } item) SelectRow(_items.IndexOf(item)); };
        _tree.ItemActivated += () => Run(Preview);
        var browser = new VBoxContainer();
        split.AddChild(browser);
        browser.AddChild(_filter);
        _filter.PlaceholderText = L("Название, сборник или автор", "Title, album or artist");
        _filter.TextChanged += query =>
        {
            int first = -1;
            for (int i = 0; i < _rows.Count; i++)
            {
                var song = _rows[i];
                _items[i].Visible = $"{song.Name} {song.Track?.Album} {song.Track?.Author}"
                    .Contains(query.Trim(), StringComparison.OrdinalIgnoreCase);
                if (first < 0 && _items[i].Visible) first = i;
            }
            if (first >= 0 && (_at < 0 || !_items[_at].Visible))
            {
                _items[first].Select(1);
                _tree.ScrollToItem(_items[first]);
            }
        };
        browser.AddChild(_tree);
        var scroll = new ScrollContainer();
        split.AddChild(scroll);
        _form.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        scroll.AddChild(_form);
        Field(L("Название", "Title"), _name);
        Field(L("Сборник", "Album"), _album);
        Field(L("Автор", "Author"), _author);
        Field(L("Громкость", "Volume"), _volume);
        _loop.Text = L("Повторять", "Loop");
        _visible.Text = L("Показывать в раздевалке", "Show in locker room");
        _random.Text = L("Включать в случайный выбор", "Include in random picks");
        _form.AddChild(_loop);
        _loop.Toggled += value => _length.Editable = !value && Editable;
        Field(L("Длительность без повтора", "Non-looping length"), _length);
        _form.AddChild(_visible);
        _form.AddChild(_random);

        AddChild(new HSeparator());
        var assignments = new HBoxContainer();
        AddChild(assignments);
        assignments.AddChild(new Label { Text = L("Музыка игры", "Game music") });
        foreach (string cue in L("Главный экран|Меню|Выбор команд|Раздевалка|Матч|Гол|Перерыв|Результаты|Победа|Поражение",
            "Title|Menus|Team selection|Locker room|Match|Goal|Half time|Results|Victory|Defeat").Split('|')) _cue.AddItem(cue);
        assignments.AddChild(_cue);
        assignments.AddChild(_choice);
        _cue.Select(0);
        _cue.ItemSelected += _ => ShowChoice();
        _choice.ItemSelected += i =>
        {
            Soundtrack.Preferences.Assignments[_keys[_cue.Selected]] = _choice.GetItemMetadata((int)i).AsString();
            Soundtrack.Save();
        };
        var levels = new HBoxContainer();
        AddChild(levels);
        Level(levels, L("Музыка", "Music"), Soundtrack.Preferences.Music, n => Soundtrack.Preferences.Music = n);
        Level(levels, L("Эффекты", "Effects"), Soundtrack.Preferences.Effects, n => Soundtrack.Preferences.Effects = n);
        Level(levels, L("Трибуны", "Stands"), Soundtrack.Preferences.Stands, n => Soundtrack.Preferences.Stands = n);
        AddChild(_message);
        VisibilityChanged += () => { if (!IsVisibleInTree()) StopPreview(); };
        ShowLibrary();
    }

    private static void Level(HBoxContainer box, string label, int current, Action<int> save)
    {
        var spin = new SpinBox { MaxValue = 100, Value = current, Suffix = "%" };
        spin.ValueChanged += n => { save((int)n); Soundtrack.Save(); MenuMusic.Stop(); };
        box.AddChild(new Label { Text = label });
        box.AddChild(spin);
    }

    private void ShowChoice()
    {
        _choice.Clear();
        _choice.AddItem(L("По умолчанию", "Default"));
        _choice.SetItemMetadata(0, "");
        foreach (var t in Soundtrack.Library.Tracks.Values.OrderByDescending(t => t.Visible))
        {
            _choice.AddItem($"{t.Album} / {t.Name}");
            int i = _choice.ItemCount - 1;
            _choice.SetItemMetadata(i, t.Id);
            if (t.Id == Soundtrack.Assigned(_keys[_cue.Selected])) _choice.Select(i);
        }
    }

    private static Button ButtonOn(Control panel, string text, Action action)
    {
        var button = new Button { Text = text };
        button.Pressed += action;
        panel.AddChild(button);
        return button;
    }

    private void Field(string label, Control field)
    {
        var line = new HBoxContainer();
        line.AddChild(new Label { Text = label });
        field.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(field);
        _form.AddChild(line);
    }

    private void Run(Action action)
    {
        try { action(); }
        catch (Exception e) when (Soundtrack.Error(e)) { _message.Text = e.Message; }
    }

    private void ShowLibrary(string key = "")
    {
        _source = null;
        Soundtrack.Reload(TeamEditorView.ModsDir);
        Populate(Soundtrack.Songs(_text, KunioSession.SoundImage != null)
            .OrderByDescending(song => song.Track?.Visible ?? true), key);
        ShowChoice();
        _message.Text = Soundtrack.Library.Errors.FirstOrDefault() ??
            L("Двойной щелчок для прослушивания. Настройки музыки игры сохраняются автоматически.",
              "Double-click to preview. Game music preferences save automatically.");
    }

    internal void Import(string path)
    {
        var src = NsfSource.Read(path);
        _source = src;
        var songs = NsfCollection.Songs(path, src).Select(track =>
        {
            if (Soundtrack.Library.Tracks.TryGetValue(track.Id, out var saved)) track = saved;
            return new Song(4, track.Name, track);
        });
        Populate(songs, "");
        _message.Text = $"{Path.GetFileName(path)}    {src.Count}   " + L("Отметьте нужные дорожки слева.", "Check the tracks to add.");
    }

    private void Populate(IEnumerable<Song> songs, string key)
    {
        StopPreview();
        _filling = true;
        _at = -1;
        _filter.Text = "";
        _items.Clear();
        _rows.Clear();
        _tree.Clear();
        var root = _tree.CreateItem();
        foreach (var song in songs) AppendSong(root, song);
        int index = Math.Max(0, _rows.FindIndex(s => s.Key == key));
        _items[index].Select(1);
        _tree.ScrollToItem(_items[index]);
        _filling = false;
        SelectRow(index);
    }

    private void AppendSong(TreeItem root, Song song)
    {
        var item = _tree.CreateItem(root);
        if (_source != null)
        {
            item.SetCellMode(0, TreeItem.TreeCellMode.Check);
            item.SetEditable(0, true);
            item.SetChecked(0, _source.Count == 1);
        }
        item.SetText(0, song.Track != null ? $"{song.Track.Number:D2}" : song.Tune >= 0x51 ? "T358" : "NES");
        item.SetText(1, song.Name);
        if (song.Track is { } t) item.SetTooltipText(1, $"{t.Album}   •   {t.Author}");
        _rows.Add(song);
        _items.Add(item);
    }

    // Leave edits in progress and an open NSF selection intact.
    internal void TrackImported(MusicTrack track)
    {
        ShowChoice();
        if (_source != null || _rows.Any(s => s.Key == track.Id)) return;
        AppendSong(_tree.GetRoot(), new Song(4, track.Name, track));
        _items[^1].Visible = $"{track.Name} {track.Album} {track.Author}".Contains(_filter.Text.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private void Capture()
    {
        if (!Editable || Selected is not { } old) return;
        var t = old with { Name = _name.Text.Trim(), Album = _album.Text.Trim(), Author = _author.Text.Trim(),
            Loop = _loop.ButtonPressed, Seconds = (int)_length.Value, Volume = (int)_volume.Value,
            Visible = _visible.ButtonPressed, Random = _random.ButtonPressed };
        _rows[_at] = new Song(4, t.Name, t);
        _items[_at].SetText(1, t.Name);
    }

    private void SelectRow(int index)
    {
        if (index < 0) return;
        Capture();
        _at = index;
        var t = Selected;
        _name.Text = _rows[index].Name;
        _album.Text = t?.Album ?? "";
        _author.Text = t?.Author ?? "";
        _volume.Value = t?.Volume ?? 100;
        _length.Value = t?.Seconds ?? 180;
        _visible.ButtonPressed = t?.Visible ?? true;
        _random.ButtonPressed = t?.Random ?? true;
        _loop.ButtonPressed = t?.Loop ?? true;
        _name.Editable = _author.Editable = _album.Editable = _volume.Editable = Editable;
        _length.Editable = Editable && !_loop.ButtonPressed;
        _loop.Disabled = _visible.Disabled = _random.Disabled = !Editable;
        _save.Text = _source == null ? L("Сохранить", "Save") : L("Добавить отмеченные", "Add checked");
        _save.Disabled = !Editable;
        _cancel.Visible = _source != null;
        _remove.Visible = _source == null && Editable;
    }

    internal void Preview()
    {
        Capture();
        var song = _rows[_at];
        var player = MenuMusic.Get(this);
        player.Play(song.Tune, song.Track?.Id ?? "", song.Track, _source?.Data);
        _elapsed = 0;
        _previewing = true;
        _message.Text = song.Name;
    }

    private void StopPreview()
    {
        _previewing = false;
        _position.Text = "";
        MenuMusic.Stop();
    }

    public override void _Process(double delta)
    {
        if (!_previewing) return;
        _elapsed += delta;
        _position.Text = $"{(int)_elapsed / 60:D2}:{(int)_elapsed % 60:D2}";
        if (MenuMusic.PreviewEnded) _previewing = false;
    }

    internal void CheckTrack(int number) => _items[number - 1].SetChecked(0, true);

    internal void SaveRows()
    {
        Capture();
        var edits = _source == null ? _rows.Select(s => s.Track).OfType<MusicTrack>()
            .Where(t => Soundtrack.Library.Owned(t.Id) && Soundtrack.Library.Tracks[t.Id] != t).ToArray()
            : _rows.Where((_, i) => _items[i].IsChecked(0)).Select(s => s.Track!).ToArray();
        if (edits.Length == 0) { _message.Text = L("Нет отмеченных дорожек или изменений", "No tracks checked or changed"); return; }
        if (_source != null)
            foreach (var t in edits)
            {
                using var decoder = Soundtrack.Open(_source.Data, t);
                decoder.Mix(new float[800], 1);
            }
        Soundtrack.Library.Save(_source, edits);
        ShowLibrary(edits[0].Id);
        _message.Text = L("Сохранено дорожек ", "Tracks saved ") + edits.Length;
    }

    private void Remove()
    {
        if (Selected == null || !Editable) return;
        Soundtrack.Library.Save(null, Array.Empty<MusicTrack>(), Selected.Id);
        ShowLibrary();
    }
}
