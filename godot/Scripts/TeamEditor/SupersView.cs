using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Shots;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

/// <summary>
/// E27.c: the "Супер-удары" tab: every super id with its name and owners (the registry's characters), "Новый" over the list (E27.h),
/// and the selected super played: a character of the shown team kicks (movement $09's T358 script with the team's art) and the ball
/// flies along the path Core computes (<see cref="ShotPreview"/>) with its own frames (<see cref="BallSprite"/>), from above and from
/// the side, with play / pause / step / restart and the table of its phases (link, subtype, frames, ball frames).
/// </summary>
public partial class SupersView : HSplitContainer
{
    /// <summary>The player movement whose script shows the kick (06:8296, movement $09, research/notes/PLAYER_BALL_ACTIONS.md).</summary>
    public const int KickMovement = 0x09;

    private const int Hold = 45;

    private readonly Strings _text;
    private readonly ArtEditorView _art;
    private readonly bool _hackDefault;
    private ItemList _list = null!;
    private Button _new = null!;
    private Label _title = null!, _info = null!;
    private CheckBox _hackRule = null!;
    private OptionButton _kicker = null!;
    private Button _play = null!;
    private ShotPreviewView _view = null!;
    private FileDialog _export = null!;
    private Button _exportButton = null!;
    private Tree _phases = null!;
    private readonly List<int> _ids = new();
    private readonly List<int> _kickFrames = new();
    private readonly List<TeamSheet> _sheets = new();
    private TeamDraft? _draft;
    private bool _playing = true, _filling;
    private int _tick, _total;

    public SupersView(Strings text, ArtEditorView art, bool hackDefault)
    {
        _text = text; _art = art; _hackDefault = hackDefault;
    }

    /// <summary>The super shown (-1 none).</summary>
    public int Super => _list != null && _list.GetSelectedItems() is { Length: > 0 } s ? _ids[s[0]] : -1;

    /// <summary>The path previewed, or null.</summary>
    public ShotPath? Path => _view?.Path;

    /// <summary>The ball's looks the path shows (distinct animation, set, bank), for the smoke.</summary>
    public int BallLooks => Path?.Frames.Select(f => (f.Animation, f.SpriteSet, f.Bank)).Distinct().Count() ?? 0;

    /// <summary>The "Новый" button (enabled by E27.h).</summary>
    public Button NewButton => _new;

    public override void _Ready()
    {
        SplitOffsets = new[] { 300 };
        var left = new VBoxContainer { CustomMinimumSize = new Vector2(260, 0) };
        var head = new HBoxContainer();
        head.AddChild(new Label { Text = _text["editor.supers.list"], SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _new = new Button { Text = _text["editor.supers.new"], Disabled = true, TooltipText = _text["editor.supers.new_later"] };
        head.AddChild(_new);
        left.AddChild(head);
        _list = new ItemList { SizeFlagsVertical = SizeFlags.ExpandFill };
        _list.ItemSelected += _ => Run();
        left.AddChild(_list);
        AddChild(left);

        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _title = new Label();
        _title.AddThemeFontSizeOverride("font_size", 22);
        right.AddChild(_title);
        var tools = new HBoxContainer();
        _hackRule = new CheckBox { Text = _text["editor.preview.hack"], ButtonPressed = _hackDefault };
        _hackRule.Toggled += _ => Run();
        tools.AddChild(_hackRule);
        tools.AddChild(new Label { Text = _text["editor.supers.kicker"] });
        _kicker = new OptionButton { CustomMinimumSize = new Vector2(180, 0) };
        _kicker.ItemSelected += _ => { if (!_filling) Restart(); };
        tools.AddChild(_kicker);
        _play = Tool(tools, "editor.anim.pause", () => { _playing = !_playing; _play.Text = _text[_playing ? "editor.anim.pause" : "editor.anim.play"]; });
        Tool(tools, "editor.anim.step", () => { _playing = false; _play.Text = _text["editor.anim.play"]; Advance(); });
        Tool(tools, "editor.supers.restart", Restart);
        _exportButton = Tool(tools, "editor.supers.export", () => _export.PopupCentered(new Vector2I(800, 500)));   // E27.d
        _exportButton.TooltipText = _text["editor.supers.export_hint"];
        right.AddChild(tools);
        _export = new FileDialog { FileMode = FileDialog.FileModeEnum.SaveFile, Access = FileDialog.AccessEnum.Filesystem, Filters = new[] { "*.png" } };
        _export.FileSelected += path => Export(path);
        AddChild(_export);
        right.AddChild(new Label { Text = _text["editor.preview.top"] + " | " + _text["editor.preview.side"], Modulate = new Color(0.75f, 0.75f, 0.75f) });
        _view = new ShotPreviewView { CustomMinimumSize = new Vector2(0, 300), Tick = 0 };
        if (KunioSession.Prg is { } rom && KunioSession.Chr is { } chr && KunioSession.Palette is { } palette)
        {
            _view.Ball = new BallSprite(rom, chr);
            _view.NesColours = palette;
        }
        _view.Kicker = KickerCell;
        _view.KickerColour = _art.Colour;
        right.AddChild(_view);
        _info = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        right.AddChild(_info);
        right.AddChild(new Label { Text = _text["editor.supers.phases"] });
        _phases = new Tree { Columns = 4, HideRoot = true, ColumnTitlesVisible = true, CustomMinimumSize = new Vector2(0, 160), SizeFlagsVertical = SizeFlags.ExpandFill };
        string[] titles = { "editor.supers.col.link", "editor.supers.col.subtype", "editor.supers.col.frames", "editor.supers.col.ball" };
        for (int c = 0; c < titles.Length; c++) _phases.SetColumnTitle(c, _text[titles[c]]);
        right.AddChild(_phases);
        AddChild(right);
        FillList();
    }

    private Button Tool(HBoxContainer box, string key, Action pressed)
    {
        var b = new Button { Text = _text[key] };
        b.Pressed += pressed;
        box.AddChild(b);
        return b;
    }

    // Every super id of the T358 rule (the original's are a subset), "$id name"; the registry's sheets for the owners.
    private void FillList()
    {
        _ids.Clear();
        _list.Clear();
        _sheets.Clear();
        if (KunioSession.Content is { } content) _sheets.AddRange(content.Teams.Entries.Select(e => TeamSheet.Of(e, _text)));
        for (int id = 0; id <= 0x30; id++)
        {
            if (!ShotPreview.IsSuper(ShotRule.Hack, id)) continue;
            _ids.Add(id);
            _list.AddItem($"${id:X2} {_text[TeamSheet.SuperKey(id)]}");
            _list.SetItemTooltip(_list.ItemCount - 1, Owners(id));
        }
    }

    // The registry's characters whose super is id: "Team: name, name; ...".
    private string Owners(int id)
    {
        var parts = new List<string>();
        foreach (TeamSheet sheet in _sheets)
        {
            var names = sheet.Characters.Where(c => c.SuperId == id).Select(c => c.Name).ToList();
            if (names.Count == TeamFile.Characters) parts.Add(sheet.Name);
            else if (names.Count > 0) parts.Add(sheet.Name + ": " + string.Join(", ", names));
        }
        return parts.Count == 0 ? _text["editor.supers.no_owner"] : string.Join("; ", parts);
    }

    /// <summary>Lists the supers again (the registry changed).</summary>
    public void Reload()
    {
        int id = Super;
        FillList();
        if (id >= 0) SelectSuper(id);
    }

    /// <summary>Shows the team: its characters as kickers; selects the first character's super.</summary>
    public void ShowTeam(TeamDraft draft, int classic)
    {
        _draft = draft;
        _filling = true;
        _kicker.Clear();
        for (int i = 0; i < draft.Characters.Count; i++)
            _kicker.AddItem(Teams.Number(classic, i).ToString(CultureInfo.InvariantCulture) + " " + (_text.Language == "ru" ? draft.Characters[i].NameRu : draft.Characters[i].NameEn));
        _kicker.Select(0);
        _filling = false;
        ShowCharacter(0);
    }

    /// <summary>Selects character <paramref name="index"/>'s super and makes the character the kicker.</summary>
    public void ShowCharacter(int index)
    {
        if (_draft is null || index < 0 || index >= _draft.Characters.Count) return;
        _filling = true;
        _kicker.Select(index);
        _filling = false;
        SelectSuper(_draft.Characters[index].SuperId);
    }

    /// <summary>Selects and plays super <paramref name="id"/>.</summary>
    public void SelectSuper(int id)
    {
        int i = _ids.IndexOf(id);
        if (i < 0) { _list.DeselectAll(); Run(); return; }
        _list.Select(i);
        _list.EnsureCurrentIsVisible();
        Run();
    }

    private void Run()
    {
        _view.Path = null;
        _phases.Clear();
        int id = Super;
        if (id < 0 || KunioSession.Prg is not { } rom) { _title.Text = ""; _info.Text = _text["editor.preview.none"]; return; }
        _title.Text = $"${id:X2} {_text[TeamSheet.SuperKey(id)]}";
        ShotRule rule = _hackRule.ButtonPressed ? ShotRule.Hack : ShotRule.Original;
        if (!ShotPreview.IsSuper(rule, id)) { _info.Text = _text["editor.preview.original_only"]; return; }
        ShotPath path = ShotPreview.Run(rom, rule, (byte)id);
        _view.Path = path;
        var links = new List<string>();
        TreeItem root = _phases.CreateItem();
        int start = 0;
        for (int f = 1; f <= path.Frames.Count; f++)
        {
            if (f < path.Frames.Count && path.Frames[f].Super == path.Frames[start].Super && path.Frames[f].Subtype == path.Frames[start].Subtype) continue;
            ShotFrame a = path.Frames[start];
            links.Add($"${a.Super:X2}/{a.Subtype}");
            TreeItem row = _phases.CreateItem(root);
            row.SetText(0, $"${a.Super:X2} {_text[TeamSheet.SuperKey(a.Super)]}");
            row.SetText(1, a.Subtype.ToString(CultureInfo.InvariantCulture));
            row.SetCustomColor(1, ShotPreviewView.SubtypeColor(a.Subtype));
            row.SetText(2, $"{start}–{f - 1}");
            row.SetText(3, string.Join(" ", Enumerable.Range(start, f - start).Select(k => path.Frames[k].Animation & 0x7F).Distinct().Select(m => $"${m:X2}")));
            start = f;
        }
        _info.Text = _text.Format("editor.preview.chain", string.Join(" → ", links)) + "; " + _text.Format("editor.preview.frames", path.Frames.Count)
            + "; " + _text["editor.preview.end." + path.End.ToString().ToLowerInvariant()] + "\n" + _text["editor.supers.owners"] + " " + Owners(id);
        Restart();
    }

    /// <summary>E27.d: writes the shown super as <paramref name="pngPath"/> (the ball's looks) and the JSON beside it (same name,
    /// <c>.json</c>); false with the reason in <see cref="Message"/>.</summary>
    public bool Export(string pngPath)
    {
        if (Path is not { } path || _view.Ball is not { } ball || KunioSession.Prg is not { } rom || KunioSession.Palette is not { } nes)
        {
            Message?.Invoke(_text["editor.supers.export_none"]);
            return false;
        }
        int id = Super;
        ReadOnlySpan<byte> sprite = ball.Colours.Slice(0x10, 16);
        var rows = new byte[48];
        for (int k = 0; k < 16; k++) nes.AsSpan((sprite[k] & 0x3F) * 3, 3).CopyTo(rows.AsSpan(k * 3));
        byte[] spriteColours = sprite.ToArray();
        var pixels = new List<ObjectPixel>();
        void Look(byte animation, byte set, byte bank, List<(int X, int Y, int Index)> into)
        {
            into.Clear();
            ball.Pixels(animation, set, bank, pixels);
            foreach (ObjectPixel p in pixels)
            {
                int index = 1;
                for (int k = 1; k < 16; k++)
                    if (k % 4 != 0 && spriteColours[k] == p.Colour) { index = k; break; }
                into.Add((p.X, p.Y, index));
            }
        }
        int character = Math.Max(0, _kicker.Selected);
        CharacterDraft? kicker = _draft != null && character < _draft.Characters.Count ? _draft.Characters[character] : null;
        var info = new SuperInfo
        {
            Id = id, NameRu = _text.WithLanguage("ru")[TeamSheet.SuperKey(id)], NameEn = _text.WithLanguage("en")[TeamSheet.SuperKey(id)],
            Rule = _hackRule.ButtonPressed ? ShotRule.Hack : ShotRule.Original,
            Power = kicker != null && kicker.SuperId == id ? kicker.SuperPower : null,
            Kicker = kicker == null ? "" : _text.Language == "ru" ? kicker.NameRu : kicker.NameEn,
        };
        try
        {
            byte[] png = SuperSheet.Png(path, Look, rows, out int w, out int h, out int ax, out int ay);
            string json = SuperSheet.Json(rom, path, info, System.IO.Path.GetFileName(pngPath), w, h, ax, ay);
            System.IO.File.WriteAllBytes(pngPath, png);
            System.IO.File.WriteAllText(System.IO.Path.ChangeExtension(pngPath, ".json"), json);
            Message?.Invoke(_text.Format("editor.supers.exported", pngPath));
            return true;
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            Message?.Invoke(_text.Format("editor.save_failed", e.Message));
            return false;
        }
    }

    /// <summary>A status line for the editor.</summary>
    public event Action<string>? Message;

    private void Restart()
    {
        BuildKick();
        _tick = 0;
        _total = _view.Launch + (Path?.Frames.Count ?? 0) + Hold;
        _view.Tick = 0;
    }

    // The kicker's frames per tick: movement $09's script until it shows its last distinct frame (the kick), which it then holds.
    private void BuildKick()
    {
        _kickFrames.Clear();
        _view.Launch = 0;
        if (_art.Image is not { } image) return;
        int script, step = 0, timer = 0;
        try { script = image.PlayerScript(KickMovement, 0); }
        catch (Exception e) when (e is InvalidOperationException or IndexOutOfRangeException) { return; }
        var ticks = new List<int>();
        for (int t = 0; t < 60; t++) ticks.Add(image.Tick(script, ref step, ref timer));
        int kick = ticks.Distinct().Last();
        int launch = ticks.IndexOf(kick);
        _kickFrames.AddRange(ticks.Take(launch + 1));
        _view.Launch = Math.Max(1, launch);
    }

    private ArtCell? KickerCell(int tick)
    {
        if (_art.Image is not { } image || _art.Art is not { } art || _kickFrames.Count == 0) return null;
        int m = _kickFrames[Math.Min(tick, _kickFrames.Count - 1)];
        int character = Math.Max(0, _kicker.Selected);
        return TeamArtSheet.Layout(image, art, _art.Body, character, m, character == TeamArt.Characters - 1);
    }

    private void Advance()
    {
        if (Path is null) return;
        _tick = _total > 0 ? (_tick + 1) % _total : 0;
        _view.Tick = _tick;
    }

    public override void _Process(double delta)
    {
        if (_playing && IsVisibleInTree()) Advance();
    }
}
