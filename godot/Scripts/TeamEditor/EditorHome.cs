using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Boot;
using Kunio.Client.Video;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

public partial class EditorHome : MarginContainer
{
    private Strings _text = null!;
    private StadiumEditor _stadiums = null!;
    private readonly Label _status = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    private readonly OptionButton _home = Choice(), _away = Choice(), _ground = Choice(), _music = Choice();
    private readonly TextureRect _preview = new() { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.Nearest,
        SizeFlagsVertical = SizeFlags.ExpandFill };
    private readonly CheckButton _stands = new();
    private static OptionButton Choice() => new() { FitToLongestItem = false, ClipText = true };
    private string L(string ru, string en) => _text.Language == "ru" ? ru : en;

    internal void Build(Strings text, TabContainer sections, StadiumEditor stadiums)
    {
        _text = text;
        _stadiums = stadiums;
        foreach (var side in new[] { "left", "top", "right", "bottom" }) AddThemeConstantOverride("margin_" + side, 22);
        var body = new HBoxContainer();
        body.AddThemeConstantOverride("separation", 24);
        AddChild(body);
        var view = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddChild(view);
        var title = new Label { Text = L("Мастерская", "Workshop") };
        title.AddThemeFontSizeOverride("font_size", 32);
        view.AddChild(title);
        var links = new HBoxContainer();
        view.AddChild(links);
        for (int i = 1; i < sections.GetTabCount(); i++)
        {
            int tab = i;
            var button = new Button { Text = sections.GetTabTitle(tab), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            button.Pressed += () => sections.CurrentTab = tab;
            links.AddChild(button);
        }
        view.AddChild(_preview);
        _stands.Text = L("Показать трибуны", "Show stands");
        _stands.Toggled += _ => Render();
        var previewTools = new HBoxContainer();
        view.AddChild(previewTools);
        _stands.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        previewTools.AddChild(_stands);
        var gallery = new Button { Text = L("Галерея стадионов", "Stadium gallery") };
        previewTools.AddChild(gallery);
        gallery.Pressed += () =>
        {
            sections.CurrentTab = 3;
            stadiums.BrowseStadiums(select: Guid.TryParse(Key(_ground), out var id) ? id : null);
        };
        var options = new VBoxContainer { CustomMinimumSize = new Vector2(322, 0), Alignment = BoxContainer.AlignmentMode.Center };
        options.AddThemeConstantOverride("separation", 9);
        body.AddChild(options);
        var heading = new Label { Text = L("Тестовый матч", "Test match") };
        heading.AddThemeFontSizeOverride("font_size", 24);
        options.AddChild(heading);
        void Field(string label, Control control)
        {
            options.AddChild(new Label { Text = label, Modulate = EditorTheme.Muted });
            options.AddChild(control);
        }
        Field(L("Хозяева  ·  игрок", "Home  ·  player"), _home);
        Field(L("Гости  ·  компьютер", "Away  ·  CPU"), _away);
        Field(L("Стадион", "Stadium"), _ground);
        Field(L("Музыка матча", "Match music"), _music);
        _ground.ItemSelected += _ => Render();
        var play = new Button { Text = L("Тестировать в игре", "Test in game"), CustomMinimumSize = new Vector2(0, 46) };
        play.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = EditorTheme.AccentDark, CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5, CornerRadiusBottomLeft = 5, CornerRadiusBottomRight = 5 });
        options.AddChild(play);
        options.AddChild(_status);
        play.Pressed += Launch;
        stadiums.SavedTest = id =>
        {
            sections.CurrentTab = 0;
            Select(_ground, id.ToString("N"));
            Render();
            Launch();
        };
    }

    private static string Key(OptionButton box) => box.Selected < 0 ? "-" : box.GetItemMetadata(box.Selected).AsString();
    private static void Add(OptionButton box, string name, string key)
    {
        box.AddItem(name);
        box.SetItemMetadata(box.ItemCount - 1, key);
    }

    private static void Select(OptionButton box, string key, int fallback = 0)
    {
        box.Selected = fallback;
        for (int i = 0; i < box.ItemCount; i++)
            if (box.GetItemMetadata(i).AsString() == key) { box.Selected = i; return; }
    }

    internal void Refresh()
    {
        if (KunioSession.Content == null) return;
        string home = Key(_home), away = Key(_away), ground = Key(_ground), music = Key(_music);
        _home.Clear();
        _away.Clear();
        foreach (var team in KunioSession.Content.Teams.Entries)
        {
            var name = team.Name(_text) + (team.IsClassic ? "" : $"  [{team.PackId}]");
            Add(_home, name, team.StableId);
            Add(_away, name, team.StableId);
        }
        Select(_home, home);
        Select(_away, away, 1);
        _ground.Clear();
        Add(_ground, L("Стандартный", "Standard"), "-");
        foreach (var design in _stadiums.Designs) Add(_ground, design.Name, design.Id.ToString("N"));
        Select(_ground, ground);
        _music.Clear();
        Add(_music, L("Как в игре", "Game default"), "-");
        foreach (var t in Soundtrack.Library.Tracks.Values.OrderByDescending(t => t.Visible))
            Add(_music, $"{t.Album} / {t.Name}", t.Id);
        Select(_music, music);
        _status.Text = L("Используются сохранённые изменения. Два тайма по 60 секунд.",
            "Uses saved changes. Two 60-second halves.");
        Render();
        GD.Print($"Editor home: {_home.ItemCount} teams, {_ground.ItemCount - 1} stadiums, {_music.ItemCount - 1} tracks");
    }

    private void Render()
    {
        var design = _stadiums.Designs.FirstOrDefault(d => d.Id.ToString("N") == Key(_ground)) ?? new StadiumFile();
        var map = _stadiums.PreviewMap(design.Weather?.Surface ?? FieldSurface.Ground);
        bool stands = _stands.ButtonPressed;
        int w = stands ? StadiumFile.StandWidth : StadiumFile.PitchWidth, h = stands ? StadiumFile.StandHeight : StadiumFile.PitchHeight;
        var pixels = new byte[w * h];
        map.Render(StadiumChoice.Skin(design, animate: false)!, stands, pixels);
        var rgb = new byte[pixels.Length * 3];
        new NesPalette(KunioSession.Palette!).ToRgb(pixels, rgb);
        using var image = Image.CreateFromData(w, h, false, Image.Format.Rgb8, rgb);
        _preview.Texture = ImageTexture.CreateFromImage(image);
    }

    private void Launch()
    {
        string exe = OS.GetExecutablePath();
        var args = new List<string>();
        if (OS.HasFeature("editor")) args.AddRange(["--path", ProjectSettings.GlobalizePath("res://")]);
        else exe = Path.Combine(Path.GetDirectoryName(exe)!, "Kunio.exe");
        args.AddRange(["--", "--no-redirect", "--pack", RomPicker.PackPath!, "--mods", TeamEditorView.ModsDir,
            "--editor-test", Key(_home), Key(_away), Key(_ground), Key(_music)]);
        _status.Text = File.Exists(exe) && OS.CreateProcess(exe, args.ToArray()) > 0
            ? L("Матч запущен. F10 на поле закроет игру.", "Match started. F10 on the pitch closes the game.")
            : L("Не удалось запустить игру. Проверьте путь ", "Could not start the game. Check ") + exe;
    }
}
