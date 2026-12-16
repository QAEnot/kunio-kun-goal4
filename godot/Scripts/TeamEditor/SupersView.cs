using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Kunio.Client.Boot;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Shots;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

/// <summary>
/// E27.c: the "Супер-удары" tab: every super id with its name and owners (the registry's characters) and the selected super played: a
/// character of the shown team kicks (movement $09's T358 script with the team's art) and the ball flies along the path Core computes
/// (<see cref="ShotPreview"/>) with its own frames (<see cref="BallSprite"/>), from above and from the side, with play / pause / step /
/// restart, a timeline of the phases (E27.h) and the table of its phases as parts (docs/CONTENT_PACKS.md §3.6).
/// E27.h: "+ Новый" starts a custom super from the selected one (its phases as parts, <see cref="ShotPreview.FromClassic"/>, or a copy
/// of a custom one); a custom super's phases are edited in the table with the preview running the draft through Core; "Импорт…" reads
/// an exported or edited sheet (PNG with its JSON); "Сохранить" writes it into its mod (<see cref="ModWriter.SaveSuper"/>), "Удалить"
/// removes it, "Назначить" gives it to the kicker of the shown team. The mods' supers follow the classic ones in the list.
/// </summary>
public partial class SupersView : HSplitContainer
{
    /// <summary>The player movement whose script shows the kick (06:8296, movement $09, research/notes/PLAYER_BALL_ACTIONS.md).</summary>
    public const int KickMovement = 0x09;

    private const int Hold = 45;

    // The phase table's columns.
    private const int ColPhase = 0, ColSpeed = 1, ColLift = 2, ColGravity = 3, ColAimX = 4, ColAimY = 5, ColDuration = 6, ColFrames = 7,
        ColWait = 8, ColStrength = 9, ColLimit = 10, ColNext = 11, ColSound = 12, ColSteps = 13, ColAfter = 14, ColLoop = 15, ColumnCount = 16;

    private static readonly string[] ColumnKeys =
        { "phase", "speed", "lift", "gravity", "aim_x", "aim_y", "duration", "frames_n", "wait", "strength", "limit", "next", "sound", "steps", "after", "loop" };

    private sealed class Item
    {
        public int Id = -1;
        public SuperEntry? Entry;
        public bool Draft;
    }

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
    private FileDialog _export = null!, _import = null!;
    private Button _exportButton = null!;
    private Tree _phases = null!;
    private HBoxContainer _editRow = null!, _editTools = null!;
    private LineEdit _idEdit = null!, _ruEdit = null!, _enEdit = null!;
    private Button _saveButton = null!, _deleteButton = null!, _removePhase = null!;
    private ConfirmationDialog _confirm = null!;
    private Action? _confirmed;
    private readonly List<Item> _items = new();
    private readonly List<int> _kickFrames = new();
    private readonly List<TeamSheet> _sheets = new();
    private TeamDraft? _draft;
    private bool _playing = true, _filling;
    private int _tick, _total, _shown = -1;

    // The custom super shown (an editable copy), its file id, names, pack (null: new, unsaved) and art.
    private CustomSuper? _custom;
    private string _customId = "", _nameRu = "", _nameEn = "";
    private string? _customPack;
    private byte[]? _artPng;
    private SuperArtLayout? _layout;
    private bool _customDirty;

    public SupersView(Strings text, ArtEditorView art, bool hackDefault)
    {
        _text = text; _art = art; _hackDefault = hackDefault;
    }

    /// <summary>The classic super shown (-1: none or a custom one).</summary>
    public int Super => _shown >= 0 && _shown < _items.Count ? _items[_shown].Id : -1;

    /// <summary>E27.h: the custom super shown (an editable draft), or null.</summary>
    public CustomSuper? Custom => _custom;

    /// <summary>E27.h: the stable id of the custom super shown (<c>pack/id</c>; a new one: <c>my-teams/id</c>).</summary>
    public string? CustomKey => _custom == null ? null : $"{_customPack ?? ModWriter.EditorPackId}/{_customId}";

    /// <summary>E27.h: the shown custom super has unsaved changes (or was never saved).</summary>
    public bool CustomDirty => _customDirty;

    /// <summary>The path previewed, or null.</summary>
    public ShotPath? Path => _view?.Path;

    /// <summary>The ball's looks the path shows (distinct animation, set, bank), for the smoke.</summary>
    public int BallLooks => Path?.Frames.Select(f => (f.Animation, f.SpriteSet, f.Bank)).Distinct().Count() ?? 0;

    /// <summary>The "Новый" button.</summary>
    public Button NewButton => _new;

    /// <summary>A status line for the editor.</summary>
    public event Action<string>? Message;

    /// <summary>E27.h: a super was saved or deleted: the editor loads the mods again (keeping its team draft), then calls
    /// <see cref="Reload"/>; the argument is the stable id to show (null: none).</summary>
    public event Action<string?>? ContentChanged;

    /// <summary>E27.h: give the kicker (character index of the shown team) a classic super (id) or a custom one (stable id).</summary>
    public event Func<int, int, string?, bool>? Assign;

    public override void _Ready()
    {
        SplitOffsets = new[] { 300 };
        var left = new VBoxContainer { CustomMinimumSize = new Vector2(260, 0) };
        var head = new HBoxContainer();
        head.AddChild(new Label { Text = _text["editor.supers.list"], SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _new = new Button { Text = _text["editor.supers.new"], TooltipText = TeamEditorView.Wrap(_text["editor.supers.new_hint"]) };
        _new.Pressed += () => NewSuper();
        head.AddChild(_new);
        left.AddChild(head);
        _list = new ItemList { SizeFlagsVertical = SizeFlags.ExpandFill };
        _list.ItemSelected += i => AskShow((int)i);
        left.AddChild(_list);
        AddChild(left);

        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _title = new Label();
        _title.AddThemeFontSizeOverride("font_size", 22);
        right.AddChild(_title);
        var tools = new HBoxContainer();
        _hackRule = new CheckBox { Text = _text["editor.preview.hack"], ButtonPressed = _hackDefault, TooltipText = Tip("editor.preview.hack") };
        _hackRule.Toggled += _ => Run();
        tools.AddChild(_hackRule);
        tools.AddChild(new Label { Text = _text["editor.supers.kicker"], TooltipText = Tip("editor.supers.kicker"), MouseFilter = MouseFilterEnum.Stop });
        _kicker = new OptionButton { CustomMinimumSize = new Vector2(180, 0), TooltipText = Tip("editor.supers.kicker") };
        _kicker.ItemSelected += _ => { if (!_filling) Restart(); };
        tools.AddChild(_kicker);
        _play = Tool(tools, "editor.anim.pause", () => { _playing = !_playing; _play.Text = _text[_playing ? "editor.anim.pause" : "editor.anim.play"]; });
        _play.TooltipText = Tip("editor.anim.pause");
        Tool(tools, "editor.anim.step", () => { _playing = false; _play.Text = _text["editor.anim.play"]; Advance(); });
        Tool(tools, "editor.supers.restart", Restart);
        _exportButton = Tool(tools, "editor.supers.export", () => _export.PopupCentered(new Vector2I(800, 500)));   // E27.d
        _exportButton.TooltipText = TeamEditorView.Wrap(_text["editor.supers.export_hint"]);
        Button import = Tool(tools, "editor.supers.import", () => _import.PopupCentered(new Vector2I(800, 500)));   // E27.h
        import.TooltipText = TeamEditorView.Wrap(_text["editor.supers.import_hint"]);
        Button assign = Tool(tools, "editor.supers.assign", () => AssignToKicker());
        assign.TooltipText = TeamEditorView.Wrap(_text["editor.supers.assign_hint"]);
        right.AddChild(tools);
        _export = new FileDialog { FileMode = FileDialog.FileModeEnum.SaveFile, Access = FileDialog.AccessEnum.Filesystem, Filters = new[] { "*.png" } };
        _export.FileSelected += path => Export(path);
        AddChild(_export);
        _import = new FileDialog { FileMode = FileDialog.FileModeEnum.OpenFile, Access = FileDialog.AccessEnum.Filesystem, Filters = new[] { "*.png" } };
        _import.FileSelected += path => ImportArt(path);
        AddChild(_import);
        _confirm = new ConfirmationDialog { Title = _text["editor.title"] };
        _confirm.Confirmed += () => { Action? a = _confirmed; _confirmed = null; a?.Invoke(); };
        AddChild(_confirm);

        // E27.h: a custom super's id, names and buttons.
        _editRow = new HBoxContainer { Visible = false };
        _editRow.AddChild(new Label { Text = _text["editor.supers.field.id"], TooltipText = Tip("editor.supers.field.id"), MouseFilter = MouseFilterEnum.Stop });
        _idEdit = new LineEdit { MaxLength = 32, CustomMinimumSize = new Vector2(130, 0) };
        _idEdit.TextChanged += t => { _customId = t; Dirty(); };
        _idEdit.TooltipText = Tip("editor.supers.field.id");
        _editRow.AddChild(_idEdit);
        _editRow.AddChild(new Label { Text = _text["editor.supers.field.name_ru"], TooltipText = Tip("editor.supers.field.name_ru"), MouseFilter = MouseFilterEnum.Stop });
        _ruEdit = new LineEdit { MaxLength = SuperFile.MaxName, CustomMinimumSize = new Vector2(150, 0) };
        _ruEdit.TextChanged += t => { _nameRu = t; Dirty(); };
        _ruEdit.TooltipText = Tip("editor.supers.field.name_ru");
        _editRow.AddChild(_ruEdit);
        _editRow.AddChild(new Label { Text = _text["editor.supers.field.name_en"], TooltipText = Tip("editor.supers.field.name_en"), MouseFilter = MouseFilterEnum.Stop });
        _enEdit = new LineEdit { MaxLength = SuperFile.MaxName, CustomMinimumSize = new Vector2(150, 0) };
        _enEdit.TextChanged += t => { _nameEn = t; Dirty(); };
        _enEdit.TooltipText = Tip("editor.supers.field.name_en");
        _editRow.AddChild(_enEdit);
        right.AddChild(_editRow);
        _editTools = new HBoxContainer { Visible = false };
        Tool(_editTools, "editor.supers.add_phase", AddPhase);
        _removePhase = Tool(_editTools, "editor.supers.remove_phase", RemovePhase);
        _saveButton = Tool(_editTools, "editor.supers.save", () => SaveCustom());
        _deleteButton = Tool(_editTools, "editor.supers.delete", AskDelete);
        right.AddChild(_editTools);

        right.AddChild(new Label { Text = _text["editor.preview.top"] + " | " + _text["editor.preview.side"], Modulate = new Color(0.75f, 0.75f, 0.75f) });
        _view = new ShotPreviewView { CustomMinimumSize = new Vector2(0, 300), Tick = 0 };
        if (KunioSession.Prg is { } rom && KunioSession.Chr is { } chr && KunioSession.Palette is { } palette)
        {
            _view.Ball = new BallSprite(rom, chr);
            _view.NesColours = palette;
        }
        _view.Kicker = KickerCell;
        _view.KickerColour = _art.Colour;
        _view.Seek += frame => { _playing = false; _play.Text = _text["editor.anim.play"]; _tick = _view.Launch + frame; _view.Tick = _tick; };
        right.AddChild(_view);
        _info = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        right.AddChild(_info);
        right.AddChild(new Label { Text = _text["editor.supers.phases"] });
        _phases = new Tree { Columns = ColumnCount, HideRoot = true, ColumnTitlesVisible = true, CustomMinimumSize = new Vector2(0, 170), SizeFlagsVertical = SizeFlags.ExpandFill };
        for (int c = 0; c < ColumnCount; c++)
        {
            _phases.SetColumnTitle(c, _text[$"editor.supers.col.{ColumnKeys[c]}"]);
            _phases.SetColumnTitleTooltipText(c, TeamEditorView.Wrap(_text[$"editor.supers.tip.{ColumnKeys[c]}"]));
            _phases.SetColumnExpand(c, c == ColSteps);
            _phases.SetColumnCustomMinimumWidth(c, c == ColSteps ? 200 : c == ColPhase ? 90 : c is ColDuration or ColAfter ? 100 : 64);
        }
        _phases.ItemEdited += PhaseEdited;
        right.AddChild(_phases);
        AddChild(right);
        FillList();
    }

    // E27.l: the tooltip of a control: its key + ".tip" (data/text), empty when there is none.
    private string Tip(string key) => _text.Has(key + ".tip") ? TeamEditorView.Wrap(_text[key + ".tip"]) : "";

    private Button Tool(HBoxContainer box, string key, Action pressed)
    {
        var b = new Button { Text = _text[key], TooltipText = Tip(key) };          // E27.l
        b.Pressed += pressed;
        box.AddChild(b);
        return b;
    }

    // Every super id of the T358 rule (the original's are a subset), "$id name"; then the mods' supers; then an unsaved draft.
    private void FillList()
    {
        _items.Clear();
        _list.Clear();
        _sheets.Clear();
        if (KunioSession.Content is { } content) _sheets.AddRange(content.Teams.Entries.Select(e => TeamSheet.Of(e, _text)));
        for (int id = 0; id <= 0x30; id++)
        {
            if (!ShotPreview.IsSuper(ShotRule.Hack, id)) continue;
            _items.Add(new Item { Id = id });
            _list.AddItem($"${id:X2} {_text[TeamSheet.SuperKey(id)]}");
            _list.SetItemTooltip(_list.ItemCount - 1, Owners(id, null));
        }
        IReadOnlyList<SuperEntry> supers = KunioSession.Content?.Teams.Supers ?? Array.Empty<SuperEntry>();
        if (supers.Count > 0 || (_custom != null && _customPack == null))
        {
            _items.Add(new Item());
            _list.AddItem(_text["editor.supers.custom_header"]);
            _list.SetItemDisabled(_list.ItemCount - 1, true);
            _list.SetItemSelectable(_list.ItemCount - 1, false);
        }
        foreach (SuperEntry e in supers)
        {
            _items.Add(new Item { Entry = e });
            _list.AddItem($"★ {e.Name(_text)}  [{e.PackId}]");
            _list.SetItemTooltip(_list.ItemCount - 1, e.StableId + "\n" + Owners(-1, e.StableId));
        }
        if (_custom != null && _customPack == null)
        {
            _items.Add(new Item { Draft = true });
            _list.AddItem($"★ {CurrentName()}  ({_text["editor.supers.unsaved"]})");
        }
    }

    private string CurrentName() => _text.Language == "ru" ? _nameRu : _nameEn;

    // The registry's characters whose super is id (or the custom super key): "Team: name, name; ...".
    private string Owners(int id, string? key)
    {
        var parts = new List<string>();
        foreach (TeamSheet sheet in _sheets)
        {
            var names = sheet.Characters.Where(c => key != null ? c.SuperRef == key : c.SuperRef == null && c.SuperId == id).Select(c => c.Name).ToList();
            if (names.Count == TeamFile.Characters) parts.Add(sheet.Name);
            else if (names.Count > 0) parts.Add(sheet.Name + ": " + string.Join(", ", names));
        }
        return parts.Count == 0 ? _text["editor.supers.no_owner"] : string.Join("; ", parts);
    }

    /// <summary>Lists the supers again (the registry changed); <paramref name="key"/> selects a custom super by stable id.</summary>
    public void Reload(string? key = null)
    {
        int id = Super;
        string? shown = key ?? (_custom != null && _customPack != null ? CustomKey : null);
        if (key != null || (_custom != null && _customPack != null)) { _custom = null; _customDirty = false; }
        FillList();
        if (shown != null && _items.FindIndex(i => i.Entry?.StableId == shown) is int k and >= 0) Show(k);
        else if (_custom != null) Show(_items.FindIndex(i => i.Draft));
        else if (id >= 0) SelectSuper(id);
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

    /// <summary>Selects character <paramref name="index"/>'s super and makes the character the kicker (a custom super being edited stays).</summary>
    public void ShowCharacter(int index)
    {
        if (_draft is null || index < 0 || index >= _draft.Characters.Count) return;
        _filling = true;
        _kicker.Select(index);
        _filling = false;
        if (_customDirty) { Restart(); return; }
        CharacterDraft c = _draft.Characters[index];
        if (c.SuperRef != null && _items.FindIndex(i => i.Entry?.StableId == c.SuperRef) is int k and >= 0) { Show(k); return; }
        SelectSuper(c.SuperId);
    }

    /// <summary>Selects and plays classic super <paramref name="id"/>.</summary>
    public void SelectSuper(int id)
    {
        int i = _items.FindIndex(x => x.Id == id && x.Entry == null && !x.Draft);
        if (i < 0) { _list.DeselectAll(); _shown = -1; Run(); return; }
        Show(i);
    }

    /// <summary>E27.h: selects a custom super of the registry by stable id; false when it is not listed.</summary>
    public bool SelectCustom(string key)
    {
        int i = _items.FindIndex(x => x.Entry?.StableId == key);
        if (i < 0) return false;
        Show(i);
        return true;
    }

    // A click on the list: an unsaved custom super is dropped only after a confirmation.
    private void AskShow(int index)
    {
        if (index == _shown) return;
        if (!_customDirty || _items[index].Draft) { Show(index); return; }
        if (_shown >= 0) _list.Select(_shown);
        Confirm(_text["editor.supers.discard_confirm"], () => { DropDraft(); Show(_items.FindIndex(i => i == _items[index])); });
    }

    private void DropDraft()
    {
        bool listed = _custom != null && _customPack == null;
        _custom = null; _customDirty = false;
        if (listed) FillList();
    }

    private void Confirm(string message, Action action)
    {
        _confirmed = action;
        _confirm.DialogText = message;
        _confirm.PopupCentered();
    }

    private void Show(int index)
    {
        if (index < 0 || index >= _items.Count) return;
        _shown = index;
        _list.Select(index);
        _list.EnsureCurrentIsVisible();
        Item item = _items[index];
        if (item.Entry is { } e)
        {
            SuperFile f = e.File;
            _custom = f.Super.Clone();
            _customId = f.Id; _nameRu = f.NameRu; _nameEn = f.NameEn; _customPack = e.PackId;
            _artPng = e.ArtPng; _layout = f.ArtLayout;
            _customDirty = false;
        }
        else if (!item.Draft) { _custom = null; _customDirty = false; }
        Run();
    }

    /// <summary>E27.h: "+ Новый": a custom super from the shown one (a classic super as parts with the original ball frames, or a copy of
    /// a custom one with its art) under a free id of <see cref="ModWriter.EditorPackId"/>; shown unsaved.</summary>
    public bool NewSuper()
    {
        if (KunioSession.Prg is not { } rom) return false;
        ShotRule rule = _hackRule.ButtonPressed ? ShotRule.Hack : ShotRule.Original;
        var taken = new HashSet<string>((KunioSession.Content?.Teams.Supers ?? Array.Empty<SuperEntry>()).Select(s => s.StableId));
        int n = 1;
        while (taken.Contains($"{ModWriter.EditorPackId}/super-{n}")) n++;
        string id = $"super-{n}", key = $"{ModWriter.EditorPackId}/{id}";
        string fromRu, fromEn;
        if (_custom != null)
        {
            _custom = _custom.Clone(key);
            fromRu = _nameRu; fromEn = _nameEn;
        }
        else
        {
            int classic = Super >= 0 && ShotPreview.IsSuper(rule, Super) ? Super : 0x1D;
            _custom = ShotPreview.FromClassic(rom, rule, classic, key);
            _artPng = null; _layout = null;
            fromRu = _text.WithLanguage("ru")[TeamSheet.SuperKey(classic)];
            fromEn = _text.WithLanguage("en")[TeamSheet.SuperKey(classic)];
        }
        _customId = id; _customPack = null;
        _nameRu = Fit(_text.WithLanguage("ru").Format("editor.supers.new_name", fromRu));
        _nameEn = Fit(_text.WithLanguage("en").Format("editor.supers.new_name", fromEn));
        _customDirty = true;
        FillList();
        Show(_items.FindIndex(i => i.Draft));
        Message?.Invoke(_text.Format("editor.supers.new_from", fromRu.Length > 0 && _text.Language == "ru" ? fromRu : fromEn));
        return true;
    }

    private static string Fit(string s) => s.Length <= SuperFile.MaxName ? s : s.Substring(0, SuperFile.MaxName);

    private void Dirty()
    {
        if (_filling || _custom == null) return;
        _customDirty = true;
        UpdateEditButtons();
    }

    private void UpdateEditButtons()
    {
        _saveButton.Disabled = _custom == null || !_customDirty;
        _deleteButton.Disabled = _custom == null || _customPack == null;
        _removePhase.Disabled = _custom == null || _custom.Phases.Count <= 1;
    }

    private void Run()
    {
        _view.Path = null;
        _view.Art = null;
        _phases.Clear();
        bool custom = _custom != null;
        _editRow.Visible = _editTools.Visible = custom;
        if (KunioSession.Prg is not { } rom) { _title.Text = ""; _info.Text = _text["editor.preview.none"]; return; }
        ShotRule rule = _hackRule.ButtonPressed ? ShotRule.Hack : ShotRule.Original;
        ShotPath path;
        CustomSuper shown;
        if (custom)
        {
            _filling = true;
            _idEdit.Text = _customId; _idEdit.Editable = _customPack == null;
            _ruEdit.Text = _nameRu; _enEdit.Text = _nameEn;
            _filling = false;
            UpdateEditButtons();
            _title.Text = $"★ {CurrentName()}" + (_customDirty ? "  *" : "");
            if (_custom!.Problem() is { } problem) { _info.Text = problem; FillPhases(_custom, true); return; }
            shown = _custom;
            path = ShotPreview.Run(rom, rule, _custom);
            if (_custom.OwnArt && _artPng != null && _layout != null)
            {
                try { _view.Art = SuperArt.Decode(_artPng, _layout); }
                catch (FormatException) { }
            }
        }
        else
        {
            int id = Super;
            if (id < 0) { _title.Text = ""; _info.Text = _text["editor.preview.none"]; return; }
            _title.Text = $"${id:X2} {_text[TeamSheet.SuperKey(id)]}";
            if (!ShotPreview.IsSuper(rule, id)) { _info.Text = _text["editor.preview.original_only"]; return; }
            path = ShotPreview.Run(rom, rule, (byte)id);
            shown = ShotPreview.FromClassic(rom, rule, id, "classic/view");
        }
        _view.Path = path;
        FillPhases(shown, custom, custom ? null : path);
        var runs = ShotPreviewView.Phases(path);
        string chain = string.Join(" → ", runs.Select(r => r.Super >= SuperTable.FirstId ? (r.Super - SuperTable.FirstId + 1).ToString(CultureInfo.InvariantCulture) : $"${r.Super:X2}"));
        _info.Text = _text.Format("editor.preview.chain", chain) + "; " + _text.Format("editor.preview.frames", path.Frames.Count)
            + "; " + _text["editor.preview.end." + path.End.ToString().ToLowerInvariant()] + "\n" + _text["editor.supers.owners"] + " "
            + (custom ? (_customPack == null ? _text["editor.supers.no_owner"] : Owners(-1, CustomKey)) : Owners(Super, null));
        Restart();
    }

    // The phases as parts; editable for a custom super. A classic super shows its chain links in the first column.
    private void FillPhases(CustomSuper super, bool edit, ShotPath? classicPath = null)
    {
        _filling = true;
        _phases.Clear();
        TreeItem root = _phases.CreateItem();
        var links = new List<int>();
        if (classicPath != null)
            foreach (var r in ShotPreviewView.Phases(classicPath)) if (r.Super != 0 && !links.Contains(r.Super)) links.Add(r.Super);
        string durations = string.Join(",", new[] { "frames", "distance", "landing" }.Select(k => _text[$"editor.supers.duration.{k}"]));
        string afters = TeamEditorView.Options(new[] { "loop", "hold", "next" }.Select(k => _text[$"editor.supers.after.{k}"]));
        string nexts = TeamEditorView.Options(new[] { _text["editor.supers.next_end"] }.Concat(Enumerable.Range(1, super.Phases.Count).Select(i => i.ToString(CultureInfo.InvariantCulture))));
        for (int i = 0; i < super.Phases.Count; i++)
        {
            SuperPhase p = super.Phases[i];
            TreeItem row = _phases.CreateItem(root);
            row.SetText(ColPhase, (i + 1).ToString(CultureInfo.InvariantCulture) + (i < links.Count ? $"  ${links[i]:X2}" : ""));
            Range(row, ColSpeed, null, p.Speed, 0, SuperPhase.MaxSpeed, 1, edit);
            Range(row, ColLift, null, p.Lift, -SuperPhase.MaxLift, SuperPhase.MaxLift, 1, edit);
            Range(row, ColGravity, null, p.Gravity, 0, 255, 1, edit);
            Range(row, ColAimX, null, p.AimX, -SuperPhase.MaxAim, SuperPhase.MaxAim, 8, edit);
            Range(row, ColAimY, null, p.AimY, -SuperPhase.MaxAim, SuperPhase.MaxAim, 8, edit);
            Range(row, ColDuration, durations, (int)p.End, 0, 2, 1, edit);
            Range(row, ColFrames, null, p.Frames, 1, SuperPhase.MaxFrames, 1, edit && p.End == PhaseEnd.Frames);
            Check(row, ColWait, p.WaitTouchdown, edit && p.End != PhaseEnd.Landing);
            Range(row, ColStrength, "1,2", p.Strength - 1, 0, 1, 1, edit);
            Check(row, ColLimit, p.SpeedLimit, edit);
            Range(row, ColNext, nexts, p.Next + 1, 0, super.Phases.Count, 1, edit);
            Range(row, ColSound, null, p.Sound, 0, 255, 1, edit);
            row.SetText(ColSteps, StepsText(p));
            row.SetEditable(ColSteps, edit);
            Range(row, ColAfter, afters, (int)p.After, 0, 2, 1, edit);
            Range(row, ColLoop, null, p.LoopFrom + 1, 1, Math.Max(1, p.Steps.Count), 1, edit && p.After == FramesEnd.Loop);
            for (int c = 0; c < ColumnCount; c++) row.SetTooltipText(c, TeamEditorView.Wrap(_text[$"editor.supers.tip.{ColumnKeys[c]}"]));   // E27.l: every cell
        }
        _filling = false;
    }

    private static void Range(TreeItem row, int col, string? options, int value, int min, int max, int step, bool edit)
    {
        if (!edit)
        {
            // Godot does not draw a read-only range cell with options: the value as text.
            string[] names = options?.Split(',') ?? Array.Empty<string>();
            row.SetText(col, options != null && value - min >= 0 && value - min < names.Length ? names[value - min] : value.ToString(CultureInfo.InvariantCulture));
            return;
        }
        row.SetCellMode(col, TreeItem.TreeCellMode.Range);
        if (options != null) row.SetText(col, options);
        row.SetRangeConfig(col, min, max, step);
        row.SetRange(col, value);
        row.SetEditable(col, edit);
    }

    private static void Check(TreeItem row, int col, bool value, bool edit)
    {
        Range(row, col, "—,✓", value ? 1 : 0, 0, 1, 1, edit);                   // a check box is hard to see in the dark theme
    }

    /// <summary>A phase's ball frames as text: "ticks:look" (look in hex) with "!sound" (hex), separated by spaces.</summary>
    public static string StepsText(SuperPhase p) =>
        string.Join(" ", p.Steps.Select(s => $"{s.Ticks}:{s.Look:X2}" + (s.Sound != 0 ? $"!{s.Sound:X2}" : "")));

    /// <summary>Parses <see cref="StepsText"/>; null when a token is not "ticks:look[!sound]" in range.</summary>
    public static List<SuperStep>? ParseSteps(string text)
    {
        var steps = new List<SuperStep>();
        foreach (string token in text.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = token.Split(':');
            if (parts.Length != 2) return null;
            string[] lookSound = parts[1].Split('!');
            if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int ticks) || ticks < 1 || ticks > SuperPhase.MaxTicks) return null;
            if (!int.TryParse(lookSound[0].TrimStart('$'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int look) || look > 255) return null;
            int sound = 0;
            if (lookSound.Length > 2 || (lookSound.Length == 2 && (!int.TryParse(lookSound[1].TrimStart('$'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out sound) || sound > 255))) return null;
            steps.Add(new SuperStep(ticks, look, sound));
        }
        return steps.Count == 0 ? null : steps;
    }

    private void PhaseEdited()
    {
        if (_filling || _custom == null || _phases.GetEdited() is not { } row) return;
        int i = row.GetIndex(), col = _phases.GetEditedColumn();
        if (i < 0 || i >= _custom.Phases.Count) return;
        SuperPhase p = _custom.Phases[i];
        int v = (int)row.GetRange(col);
        switch (col)
        {
            case ColSpeed: p.Speed = v; break;
            case ColLift: p.Lift = v; break;
            case ColGravity: p.Gravity = v; break;
            case ColAimX: p.AimX = v; break;
            case ColAimY: p.AimY = v; break;
            case ColDuration: p.End = (PhaseEnd)v; if (p.End == PhaseEnd.Landing) p.WaitTouchdown = false; break;
            case ColFrames: p.Frames = v; break;
            case ColWait: p.WaitTouchdown = v == 1; break;
            case ColStrength: p.Strength = v + 1; break;
            case ColLimit: p.SpeedLimit = v == 1; break;
            case ColNext: p.Next = v - 1; break;
            case ColSound: p.Sound = v; break;
            case ColAfter: p.After = (FramesEnd)v; break;
            case ColLoop: p.LoopFrom = Math.Clamp(v - 1, 0, p.Steps.Count - 1); break;
            case ColSteps:
                if (ParseSteps(row.GetText(col)) is { } steps)
                {
                    int maxLook = _custom.OwnArt && _layout != null ? _layout.Looks - 1 : 255;
                    if (steps.Any(s => s.Look > maxLook)) { Message?.Invoke(_text.Format("editor.supers.look_past_art", maxLook)); break; }
                    p.Steps.Clear(); p.Steps.AddRange(steps);
                    if (p.LoopFrom >= p.Steps.Count) p.LoopFrom = 0;
                }
                else Message?.Invoke(_text["editor.supers.bad_steps"]);
                break;
        }
        Changed();
    }

    /// <summary>E27.h: after a change of <see cref="Custom"/>'s values (the table or a caller): marks it unsaved and runs it again.</summary>
    public void Changed(bool now = false)
    {
        if (_custom == null) return;
        _customDirty = true;
        if (now) Run();
        else Callable.From(Run).CallDeferred();                                 // not inside the Tree's edit signal
    }

    private void AddPhase()
    {
        if (_custom == null || _custom.Phases.Count >= CustomSuper.MaxPhases) return;
        SuperPhase last = _custom.Phases[_custom.Phases.Count - 1];
        SuperPhase p = last.Clone();
        p.Next = -1;
        if (last.Next < 0) last.Next = _custom.Phases.Count;                    // the former end goes on into the new phase
        _custom.Phases.Add(p);
        Changed();
    }

    private void RemovePhase()
    {
        if (_custom == null || _custom.Phases.Count <= 1) return;
        TreeItem? selected = _phases.GetSelected();
        int i = selected?.GetIndex() ?? _custom.Phases.Count - 1;
        _custom.Phases.RemoveAt(i);
        foreach (SuperPhase p in _custom.Phases)
            p.Next = p.Next == i ? -1 : p.Next > i ? p.Next - 1 : p.Next;
        Changed();
    }

    /// <summary>E27.h: saves the shown custom super into its mod (a new one into <see cref="ModWriter.EditorPackId"/>); the editor then
    /// loads the mods again (<see cref="ContentChanged"/>). False with the reason in <see cref="Message"/>.</summary>
    public bool SaveCustom()
    {
        if (_custom == null || KunioSession.Content is not { } content) return false;
        string pack = _customPack ?? ModWriter.EditorPackId;
        if (!SuperFile.IsId(_customId)) { Message?.Invoke(_text.Format("editor.save_failed", _text["editor.bad_id"])); return false; }
        if (_customPack == null && content.Teams.FindSuper($"{pack}/{_customId}") != null)
        {
            Message?.Invoke(_text.Format("editor.save_failed", _text["editor.id_taken"]));
            return false;
        }
        if (_nameRu.Trim().Length == 0 || _nameEn.Trim().Length == 0) { Message?.Invoke(_text.Format("editor.save_failed", _text["editor.supers.no_name"])); return false; }
        try
        {
            string[] list = content.PackList.Split(',')[0].Trim().Split('@');
            string key = $"{pack}/{_customId}";
            CustomSuper super = _custom.Clone(key);
            bool art = super.OwnArt && _artPng != null && _layout != null;
            super.OwnArt = art;
            string folder = ModWriter.SaveSuper(TeamEditorView.ModsDir, pack, _text["editor.my_teams"], list[0], list.Length > 1 ? list[1] : "1.0.0",
                _customId, _nameRu.Trim(), _nameEn.Trim(), super, art ? _artPng : null, art ? _layout : null, _text);
            _custom = null; _customDirty = false;
            ContentChanged?.Invoke(key);
            bool loaded = KunioSession.Content?.Teams.FindSuper(key) != null;
            Message?.Invoke(loaded ? _text.Format("editor.supers.saved", folder) : _text.Format("editor.save_failed", key));
            return loaded;
        }
        catch (Exception e) when (e is PackValidationException or IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            Message?.Invoke(_text.Format("editor.save_failed", e.Message));
            return false;
        }
    }

    private void AskDelete()
    {
        if (_custom == null) return;
        if (_customPack == null) { DropDraft(); SelectSuper(0x1D); return; }
        Confirm(_text.Format("editor.supers.delete_confirm", CurrentName(), _customPack), () => DeleteCustom());
    }

    /// <summary>E27.h: deletes the shown saved custom super from its mod; refused while a team of the registry names it.</summary>
    public bool DeleteCustom()
    {
        if (_custom == null || _customPack == null || CustomKey is not { } key) return false;
        string owners = Owners(-1, key);
        if (_sheets.Any(s => s.Characters.Any(c => c.SuperRef == key)))
        {
            Message?.Invoke(_text.Format("editor.supers.in_use", owners));
            return false;
        }
        try
        {
            ModWriter.DeleteSuper(TeamEditorView.ModsDir, _customPack, _customId);
            string name = CurrentName();
            _custom = null; _customDirty = false;
            ContentChanged?.Invoke(null);
            bool gone = KunioSession.Content?.Teams.FindSuper(key) == null;
            Message?.Invoke(gone ? _text.Format("editor.supers.deleted", name) : _text.Format("editor.save_failed", key));
            if (gone) SelectSuper(0x1D);
            return gone;
        }
        catch (Exception e) when (e is PackValidationException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Message?.Invoke(_text.Format("editor.save_failed", e.Message));
            return false;
        }
    }

    /// <summary>E27.h: gives the shown super to the kicker of the shown team (a custom one must be saved first).</summary>
    public bool AssignToKicker()
    {
        int character = Math.Max(0, _kicker.Selected);
        if (_custom != null && (_customPack == null || _customDirty)) { Message?.Invoke(_text["editor.supers.save_first"]); return false; }
        int id = Super;
        string? key = _custom != null ? CustomKey : null;
        if (key == null && id < 0) return false;
        bool done = Assign?.Invoke(character, id, key) ?? false;
        if (done) Message?.Invoke(_text.Format("editor.supers.assigned", _kicker.GetItemText(character), _custom != null ? CurrentName() : _text[TeamSheet.SuperKey(id)]));
        return done;
    }

    /// <summary>
    /// E27.h: reads a ball sheet for the shown super: <paramref name="pngPath"/> with the JSON beside it (same name, <c>.json</c>). A
    /// format 2 JSON (a custom super export, <c>art</c> block) opens that super with its art as a new draft; the format 1 JSON of a
    /// classic export (<c>sheet</c>, <c>looks</c>) puts the art on the shown custom super (or a new one from the exported classic super),
    /// mapping its original ball frames to the sheet's cells; without a JSON the PNG replaces the art of the same layout. Problems in
    /// <see cref="Message"/>.
    /// </summary>
    public bool ImportArt(string pngPath)
    {
        try
        {
            byte[] png = File.ReadAllBytes(pngPath);
            string json = System.IO.Path.ChangeExtension(pngPath, ".json");
            if (File.Exists(json))
            {
                byte[] bytes = File.ReadAllBytes(json);
                using JsonDocument doc = JsonDocument.Parse(bytes, JsonNotes.ReadOptions);         // E27.p: the exports carry // comments
                JsonElement root = doc.RootElement;
                if (root.TryGetProperty("format", out JsonElement f) && f.GetInt32() == SuperFile.Format)
                {
                    SuperFile file = SuperFile.Parse(bytes, ModWriter.EditorPackId, json);
                    if (file.ArtLayout == null) throw new FormatException(_text["editor.supers.import_json"]);
                    SuperArt.Decode(png, file.ArtLayout);
                    string from = _text.Language == "ru" ? file.NameRu : file.NameEn;
                    _custom = file.Super;
                    _nameRu = file.NameRu; _nameEn = file.NameEn;
                    _artPng = png; _layout = file.ArtLayout;
                    StartDraftFromImport(from);
                    return Imported(file.ArtLayout.Looks);
                }
                if (!root.TryGetProperty("sheet", out JsonElement sheet) || !root.TryGetProperty("looks", out JsonElement looksJson))
                    throw new FormatException(_text["editor.supers.import_json"]);
                var layout = new SuperArtLayout(sheet.GetProperty("cellWidth").GetInt32(), sheet.GetProperty("cellHeight").GetInt32(),
                    sheet.GetProperty("anchorX").GetInt32(), sheet.GetProperty("anchorY").GetInt32(), looksJson.GetArrayLength());
                if (layout.Problem() is { } lp) throw new FormatException(lp);
                SuperArt.Decode(png, layout);
                var looks = looksJson.EnumerateArray().Select(l => (Frame: Hex(l.GetProperty("frame").GetString()!), Mirrored: l.GetProperty("mirrored").GetBoolean())).ToList();
                if (_custom == null || _custom.OwnArt)
                {
                    if (KunioSession.Prg is not { } rom) return false;
                    int super = root.TryGetProperty("super", out JsonElement s) ? Hex(s.GetString()!) : Math.Max(0, Super);
                    ShotRule rule = root.TryGetProperty("rule", out JsonElement r) && r.GetString() == "hack" ? ShotRule.Hack : ShotRule.Original;
                    if (!ShotPreview.IsSuper(rule, super)) throw new FormatException($"${super:X2}");
                    _custom = ShotPreview.FromClassic(rom, rule, super, "draft/import");
                    _nameRu = _text.WithLanguage("ru")[TeamSheet.SuperKey(super)];
                    _nameEn = _text.WithLanguage("en")[TeamSheet.SuperKey(super)];
                    StartDraftFromImport(_text[TeamSheet.SuperKey(super)]);
                }
                foreach (SuperPhase p in _custom!.Phases)
                    for (int k = 0; k < p.Steps.Count; k++)
                    {
                        SuperStep st = p.Steps[k];
                        int cell = looks.FindIndex(l => l.Frame == (st.Look & 0x7F) && l.Mirrored == st.Look < 0x80);
                        p.Steps[k] = new SuperStep(st.Ticks, Math.Max(0, cell), st.Sound);
                    }
                _custom.OwnArt = true;
                _artPng = png; _layout = layout;
                _customDirty = true;
                Run();
                return Imported(layout.Looks);
            }
            if (_custom == null || _layout == null) throw new FormatException(_text["editor.supers.import_json"]);
            SuperArt.Decode(png, _layout);
            _artPng = png;
            _custom.OwnArt = true;
            _customDirty = true;
            Run();
            return Imported(_layout.Looks);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException or JsonException or KeyNotFoundException
            or InvalidOperationException or PackValidationException)
        {
            Message?.Invoke(_text.Format("editor.supers.import_failed", e.Message));
            return false;
        }
    }

    // An imported super becomes a new unsaved draft of the editor's mod.
    private void StartDraftFromImport(string from)
    {
        var taken = new HashSet<string>((KunioSession.Content?.Teams.Supers ?? Array.Empty<SuperEntry>()).Select(s => s.StableId));
        int n = 1;
        while (taken.Contains($"{ModWriter.EditorPackId}/super-{n}")) n++;
        _customId = $"super-{n}";
        _customPack = null;
        _custom = _custom!.Clone($"{ModWriter.EditorPackId}/{_customId}");
        _nameRu = Fit(_nameRu); _nameEn = Fit(_nameEn);
        _customDirty = true;
        FillList();
        _shown = _items.FindIndex(i => i.Draft);
        if (_shown >= 0) _list.Select(_shown);
        Run();
        Message?.Invoke(_text.Format("editor.supers.new_from", from));
    }

    private bool Imported(int looks)
    {
        Message?.Invoke(_text.Format("editor.supers.imported", looks));
        return true;
    }

    private static int Hex(string s) => int.Parse(s.TrimStart('$'), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    /// <summary>E27.d: writes the shown super as <paramref name="pngPath"/> (the ball's looks) and the JSON beside it (same name,
    /// <c>.json</c>); E27.h: a custom super is written as a format 2 super file with its art (its own, or the original frames it shows
    /// drawn into a sheet), ready to edit and import. False with the reason in <see cref="Message"/>.</summary>
    public bool Export(string pngPath)
    {
        if (Path is not { } path || _view.Ball is not { } ball || KunioSession.Prg is not { } rom || KunioSession.Palette is not { } nes)
        {
            Message?.Invoke(_text["editor.supers.export_none"]);
            return false;
        }
        try
        {
            string jsonPath = System.IO.Path.ChangeExtension(pngPath, ".json");
            if (_custom != null && _custom.OwnArt && _artPng != null && _layout != null)
            {
                File.WriteAllBytes(pngPath, _artPng);
                File.WriteAllBytes(jsonPath, SuperFile.ToJson(_customId, Fit(_nameRu), Fit(_nameEn), _custom, System.IO.Path.GetFileName(pngPath), _layout, notes: _text));
                Message?.Invoke(_text.Format("editor.supers.exported", pngPath));
                return true;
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
            byte[] png = SuperSheet.Png(path, Look, rows, out int w, out int h, out int ax, out int ay);
            if (_custom != null)
            {
                // The original frames the draft shows, as cells of its own art.
                var looks = SuperSheet.Looks(path);
                CustomSuper own = _custom.Clone();
                foreach (SuperPhase p in own.Phases)
                    for (int k = 0; k < p.Steps.Count; k++)
                    {
                        SuperStep st = p.Steps[k];
                        p.Steps[k] = new SuperStep(st.Ticks, Math.Max(0, looks.ToList().FindIndex(l => l.Animation == st.Look)), st.Sound);
                    }
                own.OwnArt = true;
                File.WriteAllBytes(pngPath, png);
                File.WriteAllBytes(jsonPath, SuperFile.ToJson(_customId, Fit(_nameRu), Fit(_nameEn), own, System.IO.Path.GetFileName(pngPath),
                    new SuperArtLayout(w, h, ax, ay, Math.Max(1, looks.Count)), notes: _text));
                Message?.Invoke(_text.Format("editor.supers.exported", pngPath));
                return true;
            }
            int character = Math.Max(0, _kicker.Selected);
            CharacterDraft? kicker = _draft != null && character < _draft.Characters.Count ? _draft.Characters[character] : null;
            var info = new SuperInfo
            {
                Id = id, NameRu = _text.WithLanguage("ru")[TeamSheet.SuperKey(id)], NameEn = _text.WithLanguage("en")[TeamSheet.SuperKey(id)],
                Rule = _hackRule.ButtonPressed ? ShotRule.Hack : ShotRule.Original,
                Power = kicker != null && kicker.SuperRef == null && kicker.SuperId == id ? kicker.SuperPower : null,
                Kicker = kicker == null ? "" : _text.Language == "ru" ? kicker.NameRu : kicker.NameEn,
            };
            string json = SuperSheet.Json(rom, path, info, System.IO.Path.GetFileName(pngPath), w, h, ax, ay, _text);
            File.WriteAllBytes(pngPath, png);
            File.WriteAllText(jsonPath, json);
            Message?.Invoke(_text.Format("editor.supers.exported", pngPath));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or PackValidationException)
        {
            Message?.Invoke(_text.Format("editor.save_failed", e.Message));
            return false;
        }
    }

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
