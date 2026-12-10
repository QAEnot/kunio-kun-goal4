using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Shots;

namespace Kunio.Client.TeamEditor;

/// <summary>
/// E7.k: the team editor (docs/CONTENT_PACKS.md §3.5, §3.19), read-only: the registry's teams (classic, then mod teams; hidden ones
/// marked) and the selected team's sheet (<see cref="TeamSheet"/>). Opened by the boot when the executable is <c>KunioTeamEditor.exe</c>
/// or with <c>--team-editor</c>, after the content pack and the mods are loaded. Desktop controls, not the game's pixel UI.
/// </summary>
public partial class TeamEditorView : Control
{
    public const string ScenePath = "res://Scenes/TeamEditor.tscn";

    private Strings _text = null!;
    private ClientSettings _settings = null!;
    private ItemList _list = null!;
    private Label _title = null!;
    private GridContainer _fields = null!;
    private Tree _characters = null!;
    private ShotPreviewView _preview = null!;
    private Label _previewInfo = null!;
    private CheckBox _hackRule = null!;
    private readonly List<TeamEntry> _teams = new();

    /// <summary>The editor was asked for: the executable's name or the command line.</summary>
    public static bool Requested() =>
        Path.GetFileNameWithoutExtension(OS.GetExecutablePath()).Contains("TeamEditor", StringComparison.OrdinalIgnoreCase)
        || Array.IndexOf(OS.GetCmdlineUserArgs(), "--team-editor") >= 0;

    /// <summary>The teams listed (registry order).</summary>
    public IReadOnlyList<TeamEntry> Teams => _teams;

    /// <summary>E7.q: the super previewed (the selected character's), or null.</summary>
    public ShotPath? Preview => _preview?.Path;

    /// <summary>The sheet shown, or null.</summary>
    public TeamSheet? Sheet { get; private set; }

    public override void _Ready()
    {
        _settings = new SettingsStore().Load();
        RomPicker.LoadContentOnce();                                            // started on its own (F6 in the Godot editor)
        _text = ClientText.For(_settings);                                      // with the pack's text (players' names)
        GetWindow().Title = _text["editor.title"];
        var background = new Panel();
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(background);
        var split = new HSplitContainer { SplitOffsets = new[] { 260 } };
        split.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(split);

        var left = new VBoxContainer();
        left.AddChild(new Label { Text = _text["editor.teams"] });
        _list = new ItemList { SizeFlagsVertical = SizeFlags.ExpandFill };
        _list.ItemSelected += i => Select((int)i);
        left.AddChild(_list);
        split.AddChild(left);

        var right = new VBoxContainer();
        _title = new Label();
        _title.AddThemeFontSizeOverride("font_size", 22);
        right.AddChild(_title);
        _fields = new GridContainer { Columns = 4 };
        right.AddChild(_fields);
        right.AddChild(new HSeparator());
        right.AddChild(new Label { Text = _text["editor.characters"] });
        _characters = new Tree { Columns = Columns.Length, HideRoot = true, ColumnTitlesVisible = true, SizeFlagsVertical = SizeFlags.ExpandFill };
        for (int c = 0; c < Columns.Length; c++) _characters.SetColumnTitle(c, _text[$"editor.col.{Columns[c]}"]);
        _characters.SetColumnCustomMinimumWidth(0, 44);
        _characters.SetColumnCustomMinimumWidth(1, 120);
        _characters.SetColumnCustomMinimumWidth(6, 150);
        _characters.SetColumnCustomMinimumWidth(8, 300);
        _characters.ItemSelected += ShowSuper;
        right.AddChild(_characters);

        var previewHead = new HBoxContainer();
        previewHead.AddChild(new Label { Text = _text["editor.preview"] + "  (" + _text["editor.preview.top"] + " | " + _text["editor.preview.side"] + ")" });
        _hackRule = new CheckBox { Text = _text["editor.preview.hack"], ButtonPressed = _settings.ShotRule == ShotRule.Hack };
        _hackRule.Toggled += _ => ShowSuper();
        previewHead.AddChild(_hackRule);
        right.AddChild(previewHead);
        _preview = new ShotPreviewView { CustomMinimumSize = new Vector2(0, 200) };
        right.AddChild(_preview);
        _previewInfo = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        right.AddChild(_previewInfo);
        split.AddChild(right);

        if (KunioSession.Content is not { } content) { _title.Text = _text["editor.no_pack"]; return; }
        var hidden = new HashSet<string>(_settings.HiddenTeams);
        foreach (TeamEntry e in content.Teams.Entries)
        {
            _teams.Add(e);
            string label = e.Name(_text) + (e.IsClassic ? "" : $"  [{e.PackId}]") + (hidden.Contains(e.StableId) ? $"  ({_text["editor.hidden"]})" : "");
            _list.AddItem(label);
        }
        if (_teams.Count > 0) { _list.Select(0); Select(0); }
    }

    private static readonly string[] Columns = { "number", "name", "hp", "speed", "contact", "ai", "skills", "extra", "super", "power" };

    // AI class icons of the locker room (? heart x star, research/notes/T358-LINEUP.md).
    private static readonly string[] AiIcons = { "?", "♥", "×", "★" };

    /// <summary>Shows team <paramref name="index"/> of <see cref="Teams"/>.</summary>
    public void Select(int index)
    {
        Sheet = TeamSheet.Of(_teams[index], _text);
        _title.Text = Sheet.Name;
        foreach (Node n in _fields.GetChildren()) { _fields.RemoveChild(n); n.QueueFree(); }
        foreach (SheetField f in Sheet.Fields)
        {
            _fields.AddChild(new Label { Text = _text[f.Key] + ":", Modulate = new Color(0.75f, 0.75f, 0.75f) });
            _fields.AddChild(new Label { Text = f.Value });
        }
        _characters.Clear();
        TreeItem root = _characters.CreateItem();
        static string Hex(int v) => "$" + v.ToString("X2", CultureInfo.InvariantCulture);
        foreach (SheetCharacter c in Sheet.Characters)
        {
            TreeItem row = _characters.CreateItem(root);
            string[] cells =
            {
                c.Number.ToString(CultureInfo.InvariantCulture), c.Name, c.Hp.ToString(CultureInfo.InvariantCulture),
                c.SpeedLetter.ToString(), c.ContactStrength.ToString(CultureInfo.InvariantCulture), AiIcons[c.AiClass],
                Hex(c.Skills) + " " + Convert.ToString(c.Skills, 2).PadLeft(8, '0'), $"{Hex(c.Extra1)} {Hex(c.Extra2)}", Hex(c.SuperId) + " " + _text[TeamSheet.SuperKey(c.SuperId)],
                c.SuperPower.ToString(CultureInfo.InvariantCulture),
            };
            for (int i = 0; i < cells.Length; i++) row.SetText(i, cells[i]);
        }
        TreeItem? first = root.GetFirstChild();
        if (first != null) first.Select(0);                                        // previews the first character's super
        ShowSuper();
    }

    /// <summary>E7.q: runs the selected character's super in Core (<see cref="ShotPreview"/>) and draws it.</summary>
    public void ShowSuper()
    {
        _preview.Path = null;
        TreeItem? item = _characters.GetSelected();
        if (Sheet is null || item is null || KunioSession.Prg is not { } rom) { _previewInfo.Text = _text["editor.preview.none"]; return; }
        SheetCharacter c = Sheet.Characters[item.GetIndex()];
        ShotRule rule = _hackRule.ButtonPressed ? ShotRule.Hack : ShotRule.Original;
        string head = $"${c.SuperId:X2} {_text[TeamSheet.SuperKey(c.SuperId)]}: ";
        if (!ShotPreview.IsSuper(rule, c.SuperId)) { _previewInfo.Text = head + _text["editor.preview.original_only"]; return; }
        ShotPath path = ShotPreview.Run(rom, rule, (byte)c.SuperId);
        _preview.Path = path;
        var links = new List<string>();
        int subtype = -1;
        foreach (ShotFrame f in path.Frames)
        {
            if (f.Subtype == subtype) continue;
            subtype = f.Subtype;
            links.Add($"${f.Super:X2}/{subtype}");
        }
        _previewInfo.Text = head + _text.Format("editor.preview.chain", string.Join(" → ", links)) + "; "
            + _text.Format("editor.preview.frames", path.Frames.Count) + "; " + _text["editor.preview.end." + path.End.ToString().ToLowerInvariant()];
    }
}
