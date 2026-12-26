using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using Kunio.Game.Core.Sprites;
using Kunio.Client.Boot;
using Kunio.Client.Audio;
using Kunio.Client.Settings;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Shots;

namespace Kunio.Client.TeamEditor;

/// <summary>
/// E7.k/E7.l: the team editor (docs/CONTENT_PACKS.md §3.5, §3.19): the registry's teams (classic, then mod teams; hidden ones marked)
/// and the selected team as a <see cref="TeamDraft"/>. A classic team is read-only (hide it, or make a new team from it); a mod team
/// is edited and saved back into its mod (<see cref="ModWriter"/>); a new team goes into <see cref="ModWriter.EditorPackId"/>. Opened by
/// <c>KunioEditor.exe</c>. Use <c>--team-editor</c> to start on Teams. The legacy executable name still works.
/// </summary>
public partial class TeamEditorView : Control
{
    public const string ScenePath = "res://Scenes/TeamEditor.tscn";

    private static readonly Regex IdPattern = new("^[a-z0-9][a-z0-9-]{0,31}$", RegexOptions.CultureInvariant);

    private Strings _text = null!;
    private ClientSettings _settings = null!;
    private ItemList _list = null!;
    private Label _title = null!;
    private Label _status = null!;
    private Button _newButton = null!, _saveButton = null!, _hideButton = null!, _deleteButton = null!;
    private GridContainer _fields = null!;
    private Tree _characters = null!;
    private PopupMenu _skillsMenu = null!;                                       // E7.y: the skill flags of a character
    private TreeItem? _skillsRow;
    private SupersView _supers = null!;
    private ArtEditorView _artView = null!;
    private RosterView _roster = null!;
    private TeamArt? _art;
    private ConfirmationDialog _confirm = null!;
    private Action? _confirmed;
    private readonly List<TeamEntry> _teams = new();
    private int _selected = -1;
    private bool _filling;
    internal MusicEditor LibraryView { get; private set; } = null!;
    internal StadiumEditor Stadiums { get; private set; } = null!;
    private OptionButton? _musicChoice;
    private string _track = "";

    /// <summary>The editor was asked for: the executable's name or the command line.</summary>
    private static bool Workshop => Path.GetFileNameWithoutExtension(OS.GetExecutablePath())
        .Equals("KunioEditor", StringComparison.OrdinalIgnoreCase) || OS.GetCmdlineUserArgs().Contains("--content-editor");

    public static bool Requested() => Workshop ||
        Path.GetFileNameWithoutExtension(OS.GetExecutablePath()).Contains("TeamEditor", StringComparison.OrdinalIgnoreCase)
        || Array.IndexOf(OS.GetCmdlineUserArgs(), "--team-editor") >= 0;

    /// <summary>The mods folder written by the editor (the smoke points it at a temporary folder).</summary>
    public static string ModsDir { get; set; } = "";

    /// <summary>The teams listed (registry order).</summary>
    public IReadOnlyList<TeamEntry> Teams => _teams;

    /// <summary>The selected registry team, or null for a new team not saved yet.</summary>
    public TeamEntry? Entry => _selected >= 0 && _selected < _teams.Count ? _teams[_selected] : null;

    /// <summary>The team shown, as edited.</summary>
    public TeamDraft? Draft { get; private set; }

    /// <summary>The draft is a new team (not in a mod yet).</summary>
    public bool IsNew { get; private set; }

    /// <summary>The draft has changes not saved.</summary>
    public bool Dirty { get; private set; }

    /// <summary>The last message of the status line.</summary>
    public string Status => _status.Text;

    /// <summary>E7.q: the super previewed (E27.c: on the supers tab; the selected character's), or null.</summary>
    public ShotPath? Preview => _supers?.Path;

    /// <summary>E27.c: the supers tab.</summary>
    public SupersView Supers => _supers;
    public SkillsView Skills { get; private set; } = null!;

    private bool Editable => Draft != null && (IsNew || Entry is { IsClassic: false });

    public override void _Ready()
    {
        _settings = new SettingsStore().Load();
        RomPicker.LoadContentOnce();                                            // started on its own (F6 in the Godot editor)
        if (ModsDir.Length == 0) ModsDir = RomPicker.ModsFolder();
        _text = ClientText.For(_settings);                                      // with the pack's text (players' names)
        GetWindow().Title = _text.Language == "ru" ? "Kunio • Редактор контента" : "Kunio • Content editor";
        Theme = EditorTheme.Build();                                             // E27.m: visible, distinct controls
        var background = new Panel();
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(background);
        var split = new HSplitContainer { SplitOffsets = new[] { 230 } };
        var sections = new TabContainer();
        sections.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(sections);
        var home = new EditorHome { Name = _text.Language == "ru" ? "Главная" : "Home" };
        sections.AddChild(home);
        split.Name = _text["editor.teams"];
        sections.AddChild(split);
        LibraryView = new MusicEditor { Name = _text.Language == "ru" ? "Музыка" : "Music" };
        sections.AddChild(LibraryView);
        LibraryView.Build(_text);
        Stadiums = new StadiumEditor { Name = _text.Language == "ru" ? "Стадионы" : "Stadiums" };
        sections.AddChild(Stadiums);
        Stadiums.Build(_text);
        Stadiums.TrackImported = LibraryView.TrackImported;
        var commentary = new CommentatorEditor { Name = _text.Language == "ru" ? "Комментатор" : "Commentator" };
        sections.AddChild(commentary);
        commentary.Build(_text, Stadiums);
        sections.TabChanged += i =>
        {
            MenuMusic.Stop();
            if (i == 0) home.Refresh();
            if (i == 3) Stadiums.RefreshOptions();
            if (i == 1 && Draft != null && _musicChoice != null) MusicChoices(Draft);
        };
        sections.CurrentTab = 1;

        var left = new VBoxContainer { CustomMinimumSize = new Vector2(230, 0) };   // E27.a: the new-team button is pinned over the list
        var head = new HBoxContainer();
        head.AddChild(new Label { Text = _text["editor.teams"], SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _newButton = Tool(head, "editor.new", () => NewTeam());
        _newButton.TooltipText = _text["editor.new.hint"];
        left.AddChild(head);
        _list = new ItemList { SizeFlagsVertical = SizeFlags.ExpandFill };
        _list.ItemSelected += i => Ask((int)i);
        left.AddChild(_list);
        split.AddChild(left);

        var tabs = new TabContainer();                                          // E7.v: team | graphics
        split.AddChild(tabs);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Auto, Name = _text["editor.tab.team"] };
        tabs.AddChild(scroll);
        var artScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Auto, Name = _text["editor.tab.graphics"] };
        tabs.AddChild(artScroll);
        _artView = new ArtEditorView(_text) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _artView.Changed += Changed;
        _artView.SaveRequested += () => { Save(); _artView.Notify(Status); };
        _artView.Message += m => _status.Text = m;
        artScroll.AddChild(_artView);
        _supers = new SupersView(_text, _artView, _settings.ShotRule == ShotRule.Hack) { Name = _text["editor.tab.supers"] };   // E27.c
        tabs.AddChild(_supers);
        _supers.Message += m => _status.Text = m;
        _supers.ContentChanged += ReloadKeepingDraft;                           // E27.h: a super saved or deleted
        _supers.Assign += AssignSuper;
        Skills = new SkillsView(this, _text) { Name = _text["editor.tab.skills"] };
        tabs.AddChild(Skills);
        Skills.Edited += UpdateSkills;
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        scroll.AddChild(right);

        var tools = new HBoxContainer();
        _saveButton = Tool(tools, "editor.save", () => Save());
        _hideButton = Tool(tools, "editor.hide", ToggleHidden);
        _deleteButton = Tool(tools, "editor.delete", () => AskDelete());
        _saveButton.TooltipText = Tip("editor.save");                         // E27.l
        _hideButton.TooltipText = Tip("editor.hide");
        _deleteButton.TooltipText = Tip("editor.delete");
        right.AddChild(tools);
        _title = new Label();
        _title.AddThemeFontSizeOverride("font_size", 22);
        right.AddChild(_title);
        _status = new Label { Modulate = new Color(1f, 0.85f, 0.5f), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        right.AddChild(_status);
        _fields = new GridContainer { Columns = 4 };
        right.AddChild(_fields);
        right.AddChild(new HSeparator());
        right.AddChild(new Label { Text = _text["editor.roster"] });
        _roster = new RosterView(_artView);                                      // E27.a: the six characters standing
        right.AddChild(_roster);
        right.AddChild(new HSeparator());
        right.AddChild(new Label { Text = _text["editor.characters"] });
        _characters = new Tree
        {
            Columns = Columns.Length, HideRoot = true, ColumnTitlesVisible = true, CustomMinimumSize = new Vector2(0, 250),
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        for (int c = 0; c < Columns.Length; c++)
        {
            _characters.SetColumnTitle(c, _text[$"editor.col.{Columns[c]}"]);
            _characters.SetColumnTitleTooltipText(c, Tip($"editor.col.{Columns[c]}"));   // E27.l
            _characters.SetColumnExpand(c, c == ColSuper);
        }
        foreach ((int col, int width) in new[] { (0, 40), (1, 110), (2, 110), (3, 60), (4, 80), (5, 80), (6, 50), (7, 160), (8, 90), (ColSuper, 300), (10, 60) })
            _characters.SetColumnCustomMinimumWidth(col, width);
        _characters.ItemSelected += ShowSuper;
        _characters.ItemEdited += CharacterEdited;
        _characters.CustomPopupEdited += _ => ShowSkillsMenu();                  // E7.y
        right.AddChild(_characters);
        _skillsMenu = new PopupMenu { HideOnCheckableItemSelection = false };
        for (int b = 0; b < SkillMasks.Length; b++)
        {
            _skillsMenu.AddCheckItem($"${SkillMasks[b]:X2} {_text[SkillKey(SkillMasks[b])]}", SkillMasks[b]);
            _skillsMenu.SetItemTooltip(b, Wrap(_text[SkillKey(SkillMasks[b]) + ".tip"]));
        }
        _skillsMenu.IdPressed += SkillToggled;
        AddChild(_skillsMenu);

        _confirm = new ConfirmationDialog { Title = _text["editor.title"] };
        _confirm.Confirmed += () => { Action? a = _confirmed; _confirmed = null; a?.Invoke(); };
        AddChild(_confirm);

        if (KunioSession.Content is null) { _title.Text = _text["editor.no_pack"]; UpdateButtons(); return; }
        string[] args = OS.GetCmdlineUserArgs();                                // --team <stable id>: open on that team
        int at = Array.IndexOf(args, "--team");
        FillList(at >= 0 && at + 1 < args.Length ? args[at + 1] : null);
        home.Build(_text, sections, Stadiums);
        sections.CurrentTab = args.Contains("--commentator") ? 4 : args.Contains("--stadiums") ? 3 : args.Contains("--music") ? 2 :
            Workshop && at < 0 && !args.Any(a => a is "--team-editor" or "--art" or "--supers" or "--skills" or "--new-super") ? 0 : 1;
        if (args.Contains("--startup-log")) GD.Print($"Editor section={sections.CurrentTab} teams={_teams.Count}");
        if (Array.IndexOf(args, "--art") >= 0) Callable.From(() => tabs.CurrentTab = 1).CallDeferred();   // E7.v: open on the graphics tab
        if (Array.IndexOf(args, "--supers") >= 0) Callable.From(() => tabs.CurrentTab = 2).CallDeferred();   // E27.c: the supers tab
        if (Array.IndexOf(args, "--skills") >= 0) Callable.From(() => tabs.CurrentTab = 3).CallDeferred();
        if (Array.IndexOf(args, "--new-super") >= 0) Callable.From(() => { tabs.CurrentTab = 2; _supers.NewSuper(); }).CallDeferred();   // E27.h
    }

    private Button Tool(HBoxContainer box, string key, Action pressed)
    {
        var b = new Button { Text = _text[key] };
        b.Pressed += pressed;
        box.AddChild(b);
        return b;
    }

    private static readonly string[] Columns = { "number", "name_ru", "name_en", "hp", "speed", "contact", "ai", "skills", "extra", "super", "power" };
    private const int ColNameRu = 1, ColNameEn = 2, ColHp = 3, ColSpeed = 4, ColContact = 5, ColAi = 6, ColSkills = 7, ColSuper = 9, ColPower = 10;

    // AI class icons of the locker room (? heart x star, research/notes/T358-LINEUP.md).
    private static readonly string[] AiIcons = { "?", "♥", "×", "★" };

    // The supers a character may pick (§3.6), in the order of the super column's list.
    private static readonly int[] SuperIds = Enumerable.Range(0, 0x31).Where(TeamFile.IsSuper).ToArray();

    private void FillList(string? select)
    {
        _teams.Clear();
        _list.Clear();
        var hidden = new HashSet<string>(_settings.HiddenTeams);
        foreach (TeamEntry e in KunioSession.Content!.Teams.Entries)
        {
            _teams.Add(e);
            string label = e.Name(_text) + (e.IsClassic ? "" : $"  [{e.PackId}]") + (hidden.Contains(e.StableId) ? $"  ({_text["editor.hidden"]})" : "");
            _list.AddItem(label);
        }
        int index = select is null ? 0 : Math.Max(0, _teams.FindIndex(t => t.StableId == select));
        if (_teams.Count > 0) { _list.Select(index); Select(index); }
    }

    // A click on the list: unsaved changes are dropped only after a confirmation.
    private void Ask(int index)
    {
        if (!Dirty) { Select(index); return; }
        if (_selected >= 0) _list.Select(_selected); else _list.DeselectAll();
        Confirm(_text["editor.discard_confirm"], () => { Dirty = false; _list.Select(index); Select(index); });
    }

    private void Confirm(string message, Action action)
    {
        _confirmed = action;
        _confirm.DialogText = message;
        _confirm.PopupCentered();
    }

    /// <summary>Shows team <paramref name="index"/> of <see cref="Teams"/>.</summary>
    public void Select(int index)
    {
        _selected = index;
        IsNew = false;
        Dirty = false;
        Draft = TeamDraft.Of(_teams[index], _text, _teams[0].PackId);
        _art = ArtOf(_teams[index]);
        _status.Text = _teams[index].IsClassic ? _text["editor.classic_readonly"] : "";
        ShowDraft();
    }

    /// <summary>Starts a new team from the selected one (its draft under a free id of <see cref="ModWriter.EditorPackId"/>).</summary>
    public void NewTeam()
    {
        if (Entry is not { } from) return;
        var taken = new HashSet<string>(_teams.Select(t => t.StableId));
        int n = 1;
        while (taken.Contains($"{ModWriter.EditorPackId}/team-{n}")) n++;
        _art = _art?.Clone();                                                    // E7.v: the new team starts with the shown art
        Draft = TeamDraft.NewFrom(from, _text, _teams[0].PackId, $"team-{n}", _text.WithLanguage("ru")["editor.new_name"], _text.WithLanguage("en")["editor.new_name"]);
        _selected = -1;
        _list.DeselectAll();
        IsNew = true;
        Dirty = true;
        _status.Text = _text.Format("editor.new_from", from.Name(_text));
        ShowDraft();
    }

    private void MusicChoices(TeamDraft draft)
    {
        var list = _musicChoice!;
        list.Clear();
        int n = 256;
        foreach (var song in Soundtrack.Songs(_text, KunioSession.SoundImage != null))
        {
            list.AddItem(song.Track == null ? song.Name : $"{song.Track.Album} / {song.Name}", song.Track == null ? song.Tune : n++);
            list.SetItemMetadata(list.ItemCount - 1, song.Track?.Id ?? "");
        }
        int index = list.GetItemIndex(draft.Music);
        if (index < 0)
        {
            list.AddItem($"#{draft.Music}", draft.Music);
            index = list.ItemCount - 1;
            list.SetItemMetadata(index, "");
        }
        if (_track.Length > 0)
            for (int i = 0; i < list.ItemCount; i++)
                if (list.GetItemMetadata(i).AsString() == _track) index = i;
        list.Select(index);
    }

    private void ShowDraft()
    {
        TeamDraft d = Draft!;
        _filling = true;
        UpdateTitle();
        foreach (Node n in _fields.GetChildren()) { _fields.RemoveChild(n); n.QueueFree(); }
        bool edit = Editable;
        string look = _text[$"team.{(Entry?.ClassicIndex ?? ClassicOf(d.Template))}"];
        if (IsNew)
        {
            var id = new LineEdit { Text = d.Id, MaxLength = 32, CustomMinimumSize = new Vector2(160, 0) };
            id.TextChanged += t => { d.Id = t; Changed(); };
            Field("editor.field.id", id);
        }
        else Field("editor.field.id", new Label { Text = Entry!.StableId });
        Field("editor.field.look", new Label { Text = look });
        Field("editor.field.name_ru", Text(d.NameRu, TeamFile.MaxTeamName, edit, t => d.NameRu = t));
        Field("editor.field.name_en", Text(d.NameEn, TeamFile.MaxTeamName, edit, t => d.NameEn = t));
        Field("editor.field.ai_set", Spin(d.AiSet, 0, 3, edit, v => d.AiSet = v));
        Field("editor.field.formation1", Check(d.ForceFormation1, edit, v => d.ForceFormation1 = v));
        Field("editor.field.script_pose", Check(d.ScriptPose, edit, v => d.ScriptPose = v));
        Field("editor.field.kickoff_flag", Check(d.KickoffFlag, edit, v => d.KickoffFlag = v));
        Field("editor.field.carrier_ai", Pair(Spin(d.CarrierAi0, 0, 255, edit, v => d.CarrierAi0 = v), Spin(d.CarrierAi1, 0, 255, edit, v => d.CarrierAi1 = v)));
        Field("editor.field.stadium", Spin(d.Stadium, 0, 3, edit, v => d.Stadium = v));
        Field("editor.field.field", Spin(d.Field, 0, 3, edit, v => d.Field = v));
        Field("editor.field.weather", Spin(d.Weather, 0, 15, edit, v => d.Weather = v));
        _track = Entry != null ? Soundtrack.Assigned("team/" + Entry.StableId) : "";
        _musicChoice = new OptionButton { Disabled = !edit, FitToLongestItem = false, CustomMinimumSize = new Vector2(146, 0) };
        MusicChoices(d);
        _musicChoice.ItemSelected += i =>
        {
            _track = _musicChoice.GetItemMetadata((int)i).AsString();
            if (_musicChoice.GetItemId((int)i) < 256) d.Music = _musicChoice.GetItemId((int)i);
            Changed();
        };
        var listen = new Button { Text = "♪" };
        listen.Pressed += () =>
        {
            var player = MenuMusic.Get(this);
            if (player.Track == _track && (player.PlayingNsf || player.Current == d.Music)) MenuMusic.Stop();
            else if (_track.Length > 0) player.Play(4, _track);
            else if (Soundtrack.Songs(_text, KunioSession.SoundImage != null).Any(s => s.Tune == d.Music))
                MenuMusic.Get(this).Play((byte)d.Music);
        };
        Field("editor.field.music", Pair(_musicChoice, listen));
        Field("editor.field.palettes", Pair(Spin(d.Palette0, 0, 255, edit, v => d.Palette0 = v), Spin(d.Palette1, 0, 255, edit, v => d.Palette1 = v)));
        SpinBox points = Spin(d.SeriesPoints ?? 0, 0, 255, edit && d.SeriesPoints != null, v => d.SeriesPoints = v);
        CheckBox own = Check(d.SeriesPoints != null, edit, v => { d.SeriesPoints = v ? (int)points.Value : null; points.Editable = v; });
        own.Text = _text["editor.field.own_points"];
        Field("editor.field.series_points", Pair(own, points));

        _characters.Clear();
        TreeItem root = _characters.CreateItem();
        string superList = Options(SuperIds.Select(s => $"${s:X2} {_text[TeamSheet.SuperKey(s)]}")
            .Concat(CustomSupers.Select(e => $"★ {e.Name(_text)}")));            // E27.h: the mods' supers after the classic ones
        for (int i = 0; i < d.Characters.Count; i++)
        {
            CharacterDraft c = d.Characters[i];
            TreeItem row = _characters.CreateItem(root);
            row.SetText(0, Kunio.Game.Core.Flow.Teams.Number(Entry?.ClassicIndex ?? ClassicOf(d.Template), i).ToString(CultureInfo.InvariantCulture));
            Cell(row, ColNameRu, c.NameRu, edit);
            Cell(row, ColNameEn, c.NameEn, edit);
            Range(row, ColHp, null, c.Hp, 255, edit);
            Range(row, ColSpeed, "A,B,C,D", c.SpeedClass, 3, edit);
            Range(row, ColContact, Options(TeamSheet.ContactStrengths.Select(v => v.ToString(CultureInfo.InvariantCulture))), c.Contact, 3, edit);
            Range(row, ColAi, Options(AiIcons), c.AiClass, 3, edit);
            SkillsCell(row, c.Skills, edit);
            for (int col = 0; col < Columns.Length; col++) row.SetTooltipText(col, Tip($"editor.col.{Columns[col]}"));   // E27.l
            row.SetTooltipText(ColSkills, SkillsTip(c.Skills));
            row.SetText(8, $"${c.Extra1:X2} ${c.Extra2:X2}");
            Range(row, ColSuper, superList, SuperIndex(c), SuperIds.Length + CustomSupers.Count - 1, edit);
            Range(row, ColPower, null, c.SuperPower, 255, edit);
        }
        _artView.ShowArt(KunioSession.SpriteImage, _art, Entry?.ClassicIndex ?? ClassicOf(d.Template), edit);
        ShowRoster();
        _supers.ShowTeam(d, Entry?.ClassicIndex ?? ClassicOf(d.Template));
        Skills.ShowTeam(d, edit);
        UpdateSkills();
        root.GetFirstChild()?.Select(0);                                         // previews the first character's super
        _filling = false;
        UpdateButtons();
        ShowSuper();
    }

    // E7.v: a team's art: its own (or inherited) file, else the classic team's art in the sprite image; null without an image.
    private static TeamArt? ArtOf(TeamEntry e)
    {
        if (KunioSession.SpriteImage is not { } image) return null;
        if (e.ArtData is { } data)
        {
            try { return TeamArt.Parse(data); }
            catch (FormatException) { }
        }
        return TeamArt.FromImage(image, e.ClassicIndex);
    }

    // E7.v: the art bytes to save: null when the art equals its classic team's (the team needs no art file then).
    private byte[]? ArtToSave(int classic)
    {
        if (_art == null || KunioSession.SpriteImage is not { } image) return null;
        byte[] bytes = _art.ToBytes();
        return Entry?.ArtFile == null && bytes.AsSpan().SequenceEqual(TeamArt.FromImage(image, classic).ToBytes()) ? null : bytes;
    }

    /// <summary>E7.v: the graphics tab.</summary>
    public ArtEditorView ArtView => _artView;

    private int ClassicOf(string template) => Math.Max(0, _teams.FindIndex(t => t.StableId == template));

    private void Field(string key, Control value)
    {
        string tip = Tip(key);
        // E27.l: the label takes the mouse so that its tooltip shows; the value and its parts carry the same tooltip.
        _fields.AddChild(new Label { Text = _text[key] + ":", Modulate = new Color(0.75f, 0.75f, 0.75f), TooltipText = tip, MouseFilter = MouseFilterEnum.Stop });
        SetTip(value, tip);
        _fields.AddChild(value);
    }

    // E27.l: the tooltip of a field, column or button: its key + ".tip" (data/text), empty when there is none.
    private string Tip(string key) => _text.Has(key + ".tip") ? Wrap(_text[key + ".tip"]) : "";

    /// <summary>E27.l: a tooltip broken into lines of about <paramref name="width"/> characters (Godot does not wrap tooltips); the
    /// text's own line breaks stay.</summary>
    internal static string Wrap(string text, int width = 72)
    {
        var sb = new System.Text.StringBuilder();
        foreach (string paragraph in text.Split('\n'))
        {
            if (sb.Length > 0) sb.Append('\n');
            int line = 0;
            foreach (string word in paragraph.Split(' '))
            {
                if (line > 0 && line + 1 + word.Length > width) { sb.Append('\n'); line = 0; }
                else if (line > 0) { sb.Append(' '); line++; }
                sb.Append(word);
                line += word.Length;
            }
        }
        return sb.ToString();
    }

    private static void SetTip(Control c, string tip)
    {
        if (tip.Length == 0) return;
        c.TooltipText = tip;
        foreach (Node child in c.GetChildren())
            if (child is Control part) SetTip(part, tip);
        if (c is SpinBox spin) spin.GetLineEdit().TooltipText = tip;
    }

    private LineEdit Text(string value, int max, bool edit, Action<string> set)
    {
        var e = new LineEdit { Text = value, MaxLength = max, Editable = edit, CustomMinimumSize = new Vector2(160, 0) };
        e.TextChanged += t => { set(t); Changed(); };
        return e;
    }

    private SpinBox Spin(int value, int min, int max, bool edit, Action<int> set)
    {
        var s = new SpinBox { MinValue = min, MaxValue = max, Step = 1, Value = value, Editable = edit };
        s.ValueChanged += v => { set((int)v); Changed(); };
        return s;
    }

    private CheckBox Check(bool value, bool edit, Action<bool> set)
    {
        var c = new CheckBox { ButtonPressed = value, Disabled = !edit };
        c.Toggled += v => { set(v); Changed(); };
        return c;
    }

    private static HBoxContainer Pair(Control a, Control b)
    {
        var box = new HBoxContainer();
        box.AddChild(a);
        box.AddChild(b);
        return box;
    }

    // E7.y: the bits of roster byte 3, high to low (research/notes/T358-SKILLS.md "Registry").
    private static readonly int[] SkillMasks = { 0x80, 0x40, 0x20, 0x10, 0x08, 0x04, 0x02, 0x01 };

    private static string SkillKey(int mask) => $"editor.skill.{mask:X2}";

    // E7.y: the names of the skills that are on, empty for 0.
    private string SkillNames(int skills) =>
        string.Join(", ", SkillMasks.Where(m => (skills & m) != 0).Select(m => _text[SkillKey(m)]));

    // E27.l, E7.y: the skills tooltip: the byte, then how each skill that is on is done.
    private string SkillsTip(int skills) =>
        string.Join("\n", new[] { _text.Format("editor.col.skills.now", $"${skills:X2}") }
            .Concat(SkillMasks.Where(m => (skills & m) != 0).Select(m => Wrap(_text[SkillKey(m) + ".tip"])))
            .Append(Tip("editor.col.skills")));

    // E7.y: a custom cell (a click opens the flags popup) showing the names of the skills that are on.
    private void SkillsCell(TreeItem row, int skills, bool edit)
    {
        if (edit) row.SetCellMode(ColSkills, TreeItem.TreeCellMode.Custom);
        row.SetText(ColSkills, SkillNames(skills));
        row.SetEditable(ColSkills, edit);
    }

    private void ShowSkillsMenu()
    {
        if (Draft is null || _characters.GetEdited() is not { } row || _characters.GetEditedColumn() != ColSkills) return;
        _skillsRow = row;
        while (_skillsMenu.ItemCount > SkillMasks.Length) _skillsMenu.RemoveItem(_skillsMenu.ItemCount - 1);
        for (int i = 0; i < Draft.CustomSkills.Count; i++)
        {
            SkillDraft skill = Draft.CustomSkills[i];
            _skillsMenu.AddCheckItem("★ " + skill.Name, 256 + i);
            _skillsMenu.SetItemChecked(SkillMasks.Length + i, (skill.Characters & (1 << row.GetIndex())) != 0);
        }
        int skills = Draft.Characters[row.GetIndex()].Skills;
        for (int b = 0; b < SkillMasks.Length; b++) _skillsMenu.SetItemChecked(b, (skills & SkillMasks[b]) != 0);
        Rect2 rect = _characters.GetCustomPopupRect();
        _skillsMenu.ResetSize();
        _skillsMenu.Popup(new Rect2I((Vector2I)(_characters.GetScreenTransform() * (rect.Position + new Vector2(0, rect.Size.Y))), Vector2I.Zero));
    }

    private void SkillToggled(long id)
    {
        if (Draft is null || _skillsRow is not { } row) return;
        CharacterDraft c = Draft.Characters[row.GetIndex()];
        if (id >= 256)
        {
            var skill = Draft.CustomSkills[(int)id - 256];
            int bit = 1 << row.GetIndex();
            skill.Characters ^= bit;
            _skillsMenu.SetItemChecked(_skillsMenu.GetItemIndex((int)id), (skill.Characters & bit) != 0);
            Skills.RefreshPlayers();
            UpdateSkills();
            return;
        }
        c.Skills ^= (int)id;
        _skillsMenu.SetItemChecked(_skillsMenu.GetItemIndex((int)id), (c.Skills & (int)id) != 0);
        UpdateSkills();
    }

    private void UpdateSkills()
    {
        if (Draft == null) return;
        for (var row = _characters.GetRoot()?.GetFirstChild(); row != null; row = row.GetNext())
        {
            int i = row.GetIndex();
            int flags = Draft.Characters[i].Skills;
            var custom = Draft.CustomSkills.Where(s => (s.Characters & (1 << i)) != 0).Select(s => "★ " + s.Name).ToList();
            row.SetText(ColSkills, string.Join(", ", custom.Prepend(SkillNames(flags)).Where(n => n.Length > 0)));
            row.SetTooltipText(ColSkills, string.Join("\n", custom.Append(SkillsTip(flags))));
        }
        Changed();
    }

    private static void Cell(TreeItem row, int col, string text, bool edit)
    {
        row.SetText(col, text);
        row.SetEditable(col, edit);
    }

    /// <summary>E27.q: the options of a Tree list cell. Godot splits them at ',' and reads each as "text:id" (the popup then sets
    /// the cell to that id), so a name with a colon ("Звено $09: …") would give id 0 and a mouse pick the wrong option: an
    /// option keeps neither.</summary>
    internal static string Options(IEnumerable<string> names) =>
        string.Join(",", names.Select(n => n.Replace(",", " /").Replace(": ", " — ").Replace(":", "—")));

    // A number cell (options == null) or a list cell (comma-separated options, the value is the option's index).
    // Godot draws no text in a list cell that is not editable, so a read-only cell shows the option as plain text.
    private static void Range(TreeItem row, int col, string? options, int value, int max, bool edit)
    {
        if (!edit)
        {
            row.SetText(col, options != null && value >= 0 ? options.Split(',')[value] : value.ToString(CultureInfo.InvariantCulture));
            return;
        }
        row.SetCellMode(col, TreeItem.TreeCellMode.Range);
        if (options != null) row.SetText(col, options);
        row.SetRangeConfig(col, 0, max, 1);
        row.SetRange(col, value);
        row.SetEditable(col, edit);
    }

    private void CharacterEdited()
    {
        if (_filling || Draft is null || _characters.GetEdited() is not { } row) return;
        CharacterDraft c = Draft.Characters[row.GetIndex()];
        int col = _characters.GetEditedColumn();
        int v = (int)row.GetRange(col);
        switch (col)
        {
            case ColNameRu: c.NameRu = Fit(row.GetText(col), TeamFile.MaxPlayerName); row.SetText(col, c.NameRu); break;
            case ColNameEn: c.NameEn = Fit(row.GetText(col), TeamFile.MaxPlayerName); row.SetText(col, c.NameEn); break;
            case ColHp: c.Hp = v; break;
            case ColSpeed: c.SpeedClass = v; break;
            case ColContact: c.Contact = v; break;
            case ColAi: c.AiClass = v; break;
            case ColSkills: return;                                              // E7.y: edited by the flags popup
            case ColSuper:
                if (v < SuperIds.Length) { c.SuperId = SuperIds[v]; c.SuperRef = null; }
                else c.SuperRef = CustomSupers[v - SuperIds.Length].StableId;                           // E27.h
                break;
            case ColPower: c.SuperPower = v; break;
        }
        Changed();
        if (col is ColNameRu or ColNameEn) ShowRoster();
        if (col == ColSuper) { row.Select(0); ShowSuper(); }
        if (col is ColNameRu or ColNameEn) _supers.ShowTeam(Draft, Entry?.ClassicIndex ?? ClassicOf(Draft.Template));
        if (col is ColNameRu or ColNameEn) Skills.RefreshPlayers();
    }

    private static string Fit(string s, int max) => s.Length <= max ? s : s.Substring(0, max);

    // E27.a: the roster's labels (number and the name in the editor's language) and its frames.
    private void ShowRoster()
    {
        if (Draft is not { } d) return;
        int classic = Entry?.ClassicIndex ?? ClassicOf(d.Template);
        _roster.Show(d.Characters.Select((c, i) =>
            Kunio.Game.Core.Flow.Teams.Number(classic, i).ToString(CultureInfo.InvariantCulture) + " " + (_text.Language == "ru" ? c.NameRu : c.NameEn)).ToList());
    }

    /// <summary>E27.a: the roster on the Team tab.</summary>
    public RosterView Roster => _roster;

    private void Changed()
    {
        if (_filling) return;
        _roster.Redraw();
        Dirty = true;
        UpdateTitle();
        UpdateButtons();
    }

    private void UpdateTitle()
    {
        if (Draft is null) return;
        string name = _text.Language == "ru" ? Draft.NameRu : Draft.NameEn;
        _title.Text = name + (IsNew ? $"  ({_text["editor.unsaved"]})" : "") + (Dirty && !IsNew ? "  *" : "");
    }

    private void UpdateButtons()
    {
        bool loaded = Draft != null;
        _newButton.Disabled = Entry is null;
        _saveButton.Disabled = !loaded || !Editable || !Dirty;
        Skills.SetDirty(Dirty);
        _artView.SetDirty(Dirty);
        _hideButton.Disabled = Entry is null;
        _deleteButton.Disabled = Entry is null || Entry.IsClassic;
        if (Entry is { } e)
        {
            string key = _settings.HiddenTeams.Contains(e.StableId) ? "editor.show" : "editor.hide";
            _hideButton.Text = _text[key];
            _hideButton.TooltipText = Tip(key);
        }
    }

    /// <summary>Saves the draft into its mod (a new team into <see cref="ModWriter.EditorPackId"/>) and loads the content again;
    /// returns false with the reason in <see cref="Status"/>.</summary>
    public bool Save()
    {
        if (Draft is not { } d || !Editable) return false;
        string pack = IsNew ? ModWriter.EditorPackId : Entry!.PackId;
        if (IsNew && !IdPattern.IsMatch(d.Id)) { _status.Text = _text.Format("editor.save_failed", _text["editor.bad_id"]); return false; }
        if (IsNew && _teams.Any(t => t.StableId == $"{pack}/{d.Id}")) { _status.Text = _text.Format("editor.save_failed", _text["editor.id_taken"]); return false; }
        try
        {
            string[] list = KunioSession.Content!.PackList.Split(',')[0].Trim().Split('@');
            string folder = ModWriter.SaveTeam(ModsDir, pack, _text["editor.my_teams"], list[0], list.Length > 1 ? list[1] : "1.0.0", d, IsNew,
                ArtToSave(Entry?.ClassicIndex ?? ClassicOf(d.Template)));
            string id = $"{pack}/{d.Id}";
            Soundtrack.Preferences.Assignments["team/" + id] = _track;
            Soundtrack.Save();
            string skipped = Reload(id);
            bool loaded = KunioSession.Content!.Teams.Find(id) != null;
            _status.Text = (loaded ? _text.Format("editor.saved", folder) : _text.Format("editor.save_failed", id)) + skipped;
            return loaded;
        }
        catch (Exception e) when (e is PackValidationException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _status.Text = _text.Format("editor.save_failed", e.Message);
            return false;
        }
    }

    private void ToggleHidden()
    {
        if (Entry is not { } e) return;
        var hidden = _settings.HiddenTeams.ToList();
        if (!hidden.Remove(e.StableId)) hidden.Add(e.StableId);
        _settings.HiddenTeams = hidden.ToArray();
        new SettingsStore().Save(_settings);
        _list.SetItemText(_selected, e.Name(_text) + (e.IsClassic ? "" : $"  [{e.PackId}]") + (hidden.Contains(e.StableId) ? $"  ({_text["editor.hidden"]})" : ""));
        UpdateButtons();
    }

    /// <summary>Asks, then deletes the selected mod team (<see cref="Delete"/>).</summary>
    public void AskDelete()
    {
        if (Entry is not { IsClassic: false } e) return;
        Confirm(_text.Format("editor.delete_confirm", e.Name(_text), e.PackId), () => Delete());
    }

    /// <summary>Deletes the selected mod team from its mod and loads the content again.</summary>
    public bool Delete()
    {
        if (Entry is not { IsClassic: false } e) return false;
        try
        {
            ModWriter.DeleteTeam(ModsDir, e.PackId, e.StableId.Substring(e.PackId.Length + 1));
            if (_settings.HiddenTeams.Contains(e.StableId))
            {
                _settings.HiddenTeams = _settings.HiddenTeams.Where(h => h != e.StableId).ToArray();
                new SettingsStore().Save(_settings);
            }
            string skipped = Reload(null);
            bool gone = KunioSession.Content!.Teams.Find(e.StableId) == null;
            _status.Text = (gone ? _text.Format("editor.deleted", e.Name(_text)) : _text.Format("editor.save_failed", e.StableId)) + skipped;
            return gone;
        }
        catch (Exception x) when (x is PackValidationException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _status.Text = _text.Format("editor.save_failed", x.Message);
            return false;
        }
    }

    // E27.h: the mods' custom supers (the super column's entries after the classic ids).
    private IReadOnlyList<SuperEntry> CustomSupers => KunioSession.Content?.Teams.Supers ?? Array.Empty<SuperEntry>();

    // The super column's value of a character: a classic id's place, or a custom super's after them (-1: a ref not loaded).
    private int SuperIndex(CharacterDraft c)
    {
        if (c.SuperRef == null) return Array.IndexOf(SuperIds, c.SuperId);
        int k = CustomSupers.ToList().FindIndex(e => e.StableId == c.SuperRef);
        return k < 0 ? -1 : SuperIds.Length + k;
    }

    /// <summary>E27.h: the supers tab gives character <paramref name="character"/> a classic super (<paramref name="id"/>) or a custom
    /// one (<paramref name="key"/>); refused (false) for a classic team.</summary>
    public bool AssignSuper(int character, int id, string? key)
    {
        if (Draft is not { } d || character < 0 || character >= d.Characters.Count) return false;
        if (!Editable) { _status.Text = _text["editor.classic_readonly"]; return false; }
        CharacterDraft c = d.Characters[character];
        if (key != null) c.SuperRef = key;
        else if (TeamFile.IsSuper(id)) { c.SuperId = id; c.SuperRef = null; }
        else return false;
        if (_characters.GetRoot()?.GetChild(character) is { } row)
        {
            _filling = true;
            row.SetRange(ColSuper, SuperIndex(c));
            _filling = false;
        }
        Changed();
        return true;
    }

    /// <summary>E27.h: loads the mods again after a super was saved or deleted, keeping the team draft and its unsaved changes; the
    /// supers tab then shows <paramref name="key"/>.</summary>
    public void ReloadKeepingDraft(string? key)
    {
        if (RomPicker.PackPath is not { } pack) return;
        KunioSession.UsePack(ModSet.Load(pack, ModsDir, _settings.Mods, out IReadOnlyList<string> skipped));
        string? selected = Entry?.StableId;
        _teams.Clear();
        _teams.AddRange(KunioSession.Content!.Teams.Entries);
        _selected = selected == null ? -1 : _teams.FindIndex(t => t.StableId == selected);
        bool dirty = Dirty;
        if (Draft != null)
        {
            ShowDraft();
            Dirty = dirty;
            UpdateTitle();
            UpdateButtons();
        }
        _supers.Reload(key);
        if (skipped.Count > 0) _status.Text = string.Concat(skipped.Select(s => _text.Format("boot.mod_skipped", s) + "\n"));
    }

    // The registry again from the pack and the mods folder; returns the lines naming the mods that were skipped (a broken mod
    // elsewhere in the folder does not fail the save: the caller checks its own team).
    private string Reload(string? select)
    {
        if (RomPicker.PackPath is not { } pack) throw new InvalidOperationException(_text["editor.no_pack"]);
        KunioSession.UsePack(ModSet.Load(pack, ModsDir, _settings.Mods, out IReadOnlyList<string> skipped));
        Dirty = false;
        FillList(select);
        _supers.Reload();
        return string.Concat(skipped.Select(s => "\n" + _text.Format("boot.mod_skipped", s)));
    }

    /// <summary>E7.q / E27.c: the supers tab shows the selected character's super, the character as the kicker.</summary>
    public void ShowSuper()
    {
        if (_characters.GetSelected() is { } item) _supers.ShowCharacter(item.GetIndex());
    }
}
