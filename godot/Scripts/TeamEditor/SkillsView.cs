using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.TeamEditor;

/// <summary>Edits the selected team's draft. Save and discard use the same path as the roster.</summary>
public partial class SkillsView : ScrollContainer
{
    public enum Preset { Dash, Jump, Air, Strike, Slide, Knee }
    private static readonly int[] Directions = [0, 1, 2, 8, 4, 9, 5, 10, 6];
    private static readonly int[] Buttons = [128, 64, 192];
    private readonly TeamEditorView _editor;
    private readonly Strings _t;
    private TeamDraft? _team;
    private SkillDraft? _skill;
    private int _phase, _character;
    private PhaseDraft Phase => _skill!.Phases[_phase];
    private bool _editable, _filling;
    private ItemList _skills = null!, _phases = null!;
    private VBoxContainer _form = null!;
    private Label _status = null!, _hint = null!, _airPreview = null!;
    private LineEdit _name = null!;
    private Button _new = null!, _save = null!, _play = null!, _remove = null!, _add = null!, _up = null!, _down = null!;
    private OptionButton _buttons = null!, _direction = null!, _travel = null!, _pose = null!, _who = null!;
    private CheckBox _ball = null!, _run = null!;
    private Button _newJump = null!, _newAir = null!;
    private OptionButton _start = null!, _jump = null!;
    private SpinBox _steps = null!, _speed = null!;
    private MenuButton _newAttack = null!;
    private CheckBox _guard = null!, _bots = null!;
    private OptionButton _attack = null!, _sound = null!, _effect = null!;
    private SpinBox _reach = null!, _widthY = null!;
    private HBoxContainer _bounds = null!;
    private readonly List<CheckBox> _assigned = new();
    private Control _canvas = null!;
    private FileDialog _import = null!, _export = null!;
    private ConfirmationDialog _confirm = null!;
    private int[] _frames = [];
    public event Action? Edited;

    public SkillsView(TeamEditorView editor, Strings text) { _editor = editor; _t = text; }

    private string T(string key) => _t["editor.moves." + key];

    private static TControl Put<TControl>(Control parent, TControl item) where TControl : Control
    {
        parent.AddChild(item);
        return item;
    }

    private static Button ButtonOf(Control parent, string title, Action run)
    {
        var b = Put(parent, new Button { Text = title });
        b.Pressed += run;
        return b;
    }

    private OptionButton Choices(Control parent, IEnumerable<string> labels, Action<int> set)
    {
        var choice = Put(parent, new OptionButton());
        foreach (string s in labels) choice.AddItem(s);
        choice.ItemSelected += i => { if (!_filling) set((int)i); };
        return choice;
    }

    private SpinBox Number(Control parent, string key, int min, int max, Action<int> set)
    {
        Put(parent, new Label { Text = T(key) });
        var number = Put(parent, new SpinBox { MinValue = min, MaxValue = max, Step = 1, CustomMinimumSize = new Vector2(82, 0) });
        number.ValueChanged += n => { if (!_filling) { set((int)n); Change(); } };
        return number;
    }

    public override void _Ready()
    {
        var outer = Put(this, new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var tools = Put(outer, new HBoxContainer());
        _new = ButtonOf(tools, T("new"), () => NewSkill());
        _newJump = ButtonOf(tools, T("new_jump"), () => NewSkill(Preset.Jump));
        _newAir = ButtonOf(tools, T("new_air"), () => NewSkill(Preset.Air));
        _newAttack = Put(tools, new MenuButton { Text = T("new_attack") });
        var attacks = _newAttack.GetPopup();
        attacks.AddItem(T("strike"), (int)Preset.Strike);
        attacks.AddItem(T("slide"), (int)Preset.Slide);
        attacks.AddItem(T("knee"), (int)Preset.Knee);
        attacks.IdPressed += id => NewSkill((Preset)id);
        _save = ButtonOf(tools, T("save"), () =>
        {
            string? name = _skill?.Name;
            int phase = _phase, character = _character;
            bool saved = _editor.Save();
            int index = saved && name != null ? _team!.CustomSkills.FindIndex(s => s.Name == name) : -1;
            if (index >= 0)
            {
                SelectSkill(index);
                _character = character;
                _who.Select(character);
                SelectPhase(phase);
            }
            _status.Text = _editor.Status;
        });
        _status = Put(outer, new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(600, 0) });
        var body = Put(outer, new HBoxContainer());
        var left = Put(body, new VBoxContainer { CustomMinimumSize = new Vector2(192, 0) });
        Put(left, new Label { Text = T("list") });
        _skills = Put(left, new ItemList { CustomMinimumSize = new Vector2(186, 168) });
        _skills.ItemSelected += i => SelectSkill((int)i);
        Put(left, new Label { Text = T("assign") });
        for (int i = 0; i < TeamFile.Characters; i++)
        {
            int n = i;
            var box = Put(left, new CheckBox());
            box.Toggled += on => { if (!_filling) Assign(n, on); };
            _assigned.Add(box);
        }
        _form = Put(body, new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _hint = Put(body, new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(400, 0) });
        var title = Put(_form, new HBoxContainer());
        _name = Put(title, new LineEdit { MaxLength = 40, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _name.TextChanged += name =>
        {
            if (_filling || _skill == null) return;
            _skill.Name = name;
            _skills.SetItemText(_team!.CustomSkills.IndexOf(_skill), name);
            Change();
        };
        _confirm = new ConfirmationDialog();
        AddChild(_confirm);
        _confirm.Confirmed += () =>
        {
            if (!_editable || _skill == null) return;
            _team!.CustomSkills.Remove(_skill);
            ShowTeam(_team, true);
            Edited?.Invoke();
        };
        var focus = Put(title, new CheckBox { Text = T("focus") });
        ButtonOf(title, _t["editor.delete"], () =>
        {
            _confirm.DialogText = _t.Format("editor.moves.confirm", _skill!.Name);
            _confirm.PopupCentered();
        });
        var trigger = Put(_form, new HBoxContainer());
        Put(trigger, new Label { Text = T("trigger") });
        _buttons = Choices(trigger, ["A", "B", "A+B"], i => { _skill!.Buttons = Buttons[i]; Change(); });
        _direction = Choices(trigger, Directions.Select(d => T("dir" + d)), i => { _skill!.Direction = Directions[i]; Change(); });
        _direction.TooltipText = T("facing");
        _ball = Put(trigger, new CheckBox { Text = T("ball"), TooltipText = T("condition") });
        _ball.Toggled += on => { if (!_filling) { _skill!.WithBall = on; Change(); } };
        var context = Put(_form, new HFlowContainer());
        Put(context, new Label { Text = T("start") });
        _start = Choices(context, [T("ground"), T("air")], i =>
        {
            _skill!.InAir = i == 1;
            UpdateJumpOptions();
            Change();
        });
        _run = Put(context, new CheckBox { Text = T("run"), TooltipText = T("exit_hint") });
        _run.Toggled += on => { if (!_filling) { _skill!.RunOut = on; Change(); } };
        _bots = Put(context, new CheckBox { Text = T("bots"), TooltipText = T("bot_hint") });
        _bots.Toggled += on => { if (!_filling) { _skill!.AllowBots = on; Change(); } };

        var strip = Put(_form, new HBoxContainer());
        _phases = Put(strip, new ItemList { CustomMinimumSize = new Vector2(327, 133), SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _phases.ItemSelected += i => SelectPhase((int)i);
        var commands = Put(strip, new VBoxContainer());
        _add = ButtonOf(commands, T("add"), DuplicatePhase);
        _remove = ButtonOf(commands, T("remove"), RemovePhase);
        var order = Put(commands, new HBoxContainer());
        _up = ButtonOf(order, "↑", () => Move(-1));
        _down = ButtonOf(order, "↓", () => Move(1));
        _up.SizeFlagsHorizontal = _down.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        var parameters = Put(_form, new VBoxContainer());
        focus.Toggled += on =>
        {
            trigger.Visible = context.Visible = parameters.Visible = !on;
            _phases.CustomMinimumSize = new Vector2(327, on ? 107 : 133);
        };
        var motion = Put(parameters, new HFlowContainer());
        Put(motion, new Label { Text = T("motion") });
        _travel = Choices(motion, Directions.Select(d => T("dir" + d)), i => { Phase.Direction = Directions[i]; Change(); });
        _travel.TooltipText = T("facing");
        _speed = Number(Put(motion, new HBoxContainer()), "speed", 0, 15, n => Phase.Speed = n);
        var launch = Put(parameters, new HBoxContainer());
        Put(launch, new Label { Text = T("takeoff") });
        _jump = Choices(launch, [T("jump0"), T("jump1"), T("jump2")], i =>
        {
            Phase.Jump = (SkillJump)i;
            UpdateJumpOptions();
            Change();
        });
        Put(launch, new Label { Text = T("jump_hint"), Modulate = EditorTheme.Muted });
        var contact = Put(parameters, new HBoxContainer());
        Put(contact, new Label { Text = T("attack") });
        _attack = Choices(contact, [T("none"), T("hit"), T("power"), T("slide")], i =>
        {
            Phase.Attack = (SkillAttack)i;
            if (i == 0) Phase.Reach = Phase.WidthY = 0;
            ShowPhase(_phase);
            Change();
        });
        _attack.TooltipText = T("attack_hint");
        _guard = Put(contact, new CheckBox { Text = T("guard"), TooltipText = T("guard_hint") });
        _guard.Toggled += on => { if (!_filling) { Phase.Protected = on; Change(); } };
        _bounds = Put(parameters, new HBoxContainer());
        _reach = Number(_bounds, "reach", 0, 31, n => Phase.Reach = n);
        _widthY = Number(_bounds, "width_y", 0, 31, n => Phase.WidthY = n);
        _reach.TooltipText = _widthY.TooltipText = T("area_hint");
        Put(_bounds, new Label { Text = T("auto_area"), Modulate = EditorTheme.Muted });
        var cues = Put(parameters, new HBoxContainer());
        Put(cues, new Label { Text = T("sound") });
        _sound = Choices(cues, [T("auto"), T("takeoff"), T("swing"), T("hit"), T("power")],
            i => { Phase.Sound = (SkillSound)i; Change(); });
        Put(cues, new Label { Text = T("effect") });
        _effect = Choices(cues, [T("none"), T("trail"), T("spark"), T("shield")],
            i => { Phase.Effect = (SkillEffect)i; Change(); });
        var poseRow = Put(_form, new HFlowContainer());
        var art = Put(poseRow, new HBoxContainer());
        Put(art, new Label { Text = T("pose") });
        ButtonOf(art, "‹", () => NextPose(-1));
        _pose = Choices(art, [], i => SetPose(i));
        ButtonOf(art, "›", () => NextPose(1));
        ButtonOf(art, _t["editor.art.paint_frame"], OpenPainter);
        _who = Choices(art, [], i => { _character = i; _canvas.QueueRedraw(); InvalidateFrames(); });
        _import = Dialog(FileDialog.FileModeEnum.OpenFile, ImportFile);
        _export = Dialog(FileDialog.FileModeEnum.SaveFile, ExportFile);
        var png = Put(poseRow, new HBoxContainer());
        ButtonOf(png, T("import"), () => ChoosePng(_import)).TooltipText = T("format");
        ButtonOf(png, T("export"), () => ChoosePng(_export)).TooltipText = T("format");
        var copy = Put(poseRow, new HBoxContainer());
        ButtonOf(copy, T("frame_copy"), () => CopyFrame()).TooltipText = T("transfer_hint");
        _pasteFrame = ButtonOf(copy, T("frame_paste"), () => PasteFrame());
        _pasteFrame.TooltipText = T("transfer_hint");
        _pasteFrame.Disabled = true;
        foreach (var group in new[] { png, copy })
            foreach (var button in group.GetChildren().OfType<Button>()) button.AddThemeFontSizeOverride("font_size", 15);
        BuildTimeline();
        _canvas = Put(_form, new Control { CustomMinimumSize = new Vector2(480, 232), SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _canvas.Draw += DrawPreview;
        _airPreview = Put(_form, new Label { Text = T("air_preview"), Modulate = EditorTheme.Muted, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        Put(_form, new Label { Text = T("format"), Modulate = EditorTheme.Muted, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        VisibilityChanged += () => { _dragFrom = _dropAt = -1; _canvas.QueueRedraw(); InvalidateFrames(); };
    }

    public void SetDirty(bool dirty) => _save.Disabled = !_editable || !dirty;

    public void ShowTeam(TeamDraft team, bool editable)
    {
        _team = team;
        _editable = editable;
        UpdateCreateButtons();
        SetDirty(_editor.Dirty);
        _skills.Clear();
        foreach (var s in team.CustomSkills) _skills.AddItem(s.Name);
        _frames = _editor.ArtView.Image is { } img ? TeamArtSheet.EditorFrames(img).ToArray() : [];
        _pose.Clear();
        _pose.AddItem(T("auto"));
        foreach (int m in _frames) _pose.AddItem($"${m:X2}");
        _pose.AddItem("PNG");
        _status.Text = editable ? T("help") : _t["editor.classic_readonly"];
        _character = 0;
        SelectSkill(team.CustomSkills.Count > 0 ? 0 : -1);
    }

    private void SelectSkill(int index)
    {
        _dragFrom = _dropAt = -1;
        _first = 0;
        _skill = index >= 0 ? _team!.CustomSkills[index] : null;
        _form.Visible = _skill != null && _editable;
        _hint.Visible = !_form.Visible;
        _hint.Text = _editable ? T("empty") : T("copy");
        if (_skill != null && _skill.Characters != 0 && (_skill.Characters & (1 << _character)) == 0)
            _character = Enumerable.Range(0, TeamFile.Characters).First(i => (_skill.Characters & (1 << i)) != 0);
        RefreshPlayers();
        if (_skill == null) return;
        _skills.Select(index);
        _filling = true;
        _name.Text = _skill.Name;
        _direction.Select(Array.IndexOf(Directions, _skill.Direction));
        _buttons.Select(Array.IndexOf(Buttons, _skill.Buttons));
        _ball.ButtonPressed = _skill.WithBall;
        _start.Select(_skill.InAir ? 1 : 0);
        _run.ButtonPressed = _skill.RunOut;
        _bots.ButtonPressed = _skill.AllowBots;
        _filling = false;
        _phase = 0;
        RebuildPhases();
        SelectPhase(0);
    }

    public void RefreshPlayers()
    {
        if (_team == null) return;
        _filling = true;
        _who.Clear();
        for (int i = 0; i < _assigned.Count; i++)
        {
            var c = _team.Characters[i];
            string name = (i + 1) + "  " + (_t.Language == "ru" ? c.NameRu : c.NameEn);
            _assigned[i].Text = name;
            _assigned[i].Disabled = !_editable || _skill == null;
            _assigned[i].ButtonPressed = _skill != null && (_skill.Characters & 1 << i) != 0;
            _who.AddItem(name);
        }
        _who.Select(_character);
        _filling = false;
    }

    private void UpdateCreateButtons() =>
        _new.Disabled = _newJump.Disabled = _newAir.Disabled = _newAttack.Disabled =
            !_editable || _team!.CustomSkills.Count >= CustomSkill.MaxSkills;

    public bool NewSkill(Preset preset = Preset.Dash)
    {
        if (!_editable || _team == null || _team.CustomSkills.Count >= CustomSkill.MaxSkills) return false;
        int n = 1;
        string name;
        string prefix = T(preset switch
        {
            Preset.Jump => "leap", Preset.Air => "air_move", Preset.Strike => "strike",
            Preset.Slide => "slide", Preset.Knee => "knee", _ => "dash"
        });
        do name = prefix + " " + n++; while (_team.CustomSkills.Any(s => s.Name == name));
        int Pose(int action, int index)
        {
            var frames = _editor.ArtView.Animations.States.FirstOrDefault(s => s.Index == action)?.Frames;
            return frames != null && index < frames.Count && _frames.Contains((int)frames[index]) ? frames[index] : -1;
        }
        var skill = new SkillDraft { Name = name };
        if (preset is Preset.Strike or Preset.Slide or Preset.Knee)
        {
            bool knee = preset == Preset.Knee, slide = preset == Preset.Slide;
            skill.WithBall = skill.RunOut = false;
            skill.Buttons = slide ? 128 : 64;
            skill.Direction = knee ? 9 : 1;
            skill.Phases =
            [
                new() { Steps = 2, Direction = 1, Speed = 3, Pose = Pose(0x21, 0), Sound = SkillSound.Swing },
                new()
                {
                    Steps = knee ? 10 : slide ? 7 : 4, Direction = 1, Speed = slide ? 6 : 4,
                    Jump = knee ? SkillJump.Normal : SkillJump.None,
                    Attack = knee ? SkillAttack.Strike : slide ? SkillAttack.Slide : SkillAttack.Power,
                    Pose = Pose(knee ? 0x3B : slide ? 0x23 : 0x19, 0),
                    Effect = slide ? SkillEffect.Speed : SkillEffect.Spark
                },
                new() { Steps = knee ? 7 : 3, Direction = 1, Speed = 2 }
            ];
        }
        else if (preset == Preset.Jump)
        {
            skill.Direction = 9;
            skill.Phases =
            [
                new() { Steps = 3, Direction = 1, Speed = 5, Pose = Pose(0x21, 0) },
                new() { Steps = 8, Direction = 1, Speed = 4, Jump = SkillJump.Normal, Pose = Pose(0x30, 0) },
                new() { Steps = 9, Direction = 1, Speed = 3, Pose = Pose(0x30, 1) }
            ];
        }
        else if (preset == Preset.Air)
        {
            skill.InAir = true;
            skill.RunOut = false;
            skill.Buttons = 64;
            skill.Phases =
            [
                new() { Steps = 3, Direction = 9, Speed = 5, Pose = Pose(0x57, 0) },
                new() { Steps = 3, Direction = 1, Speed = 4, Pose = Pose(0x30, 1) }
            ];
        }
        else
        {
            skill.Phases =
            [
                new() { Steps = 4, Direction = 1, Speed = 6, Pose = Pose(0x21, 0) },
                new() { Steps = 3, Direction = 8, Speed = 4, Pose = Pose(0x2F, 0) },
                new() { Steps = 2, Direction = 1, Speed = 3, Pose = Pose(0x21, 1) }
            ];
        }
        _team.CustomSkills.Add(skill);
        _skills.AddItem(name);
        UpdateCreateButtons();
        SelectSkill(_team.CustomSkills.Count - 1);
        Change();
        return true;
    }

    public void Assign(int i, bool on)
    {
        if (!_editable || _skill == null || (uint)i >= _assigned.Count) return;
        int bit = 1 << i;
        _skill.Characters = on ? _skill.Characters | bit : _skill.Characters & ~bit;
        if (on) _character = i;
        RefreshPlayers();
        Change();
    }

    private string Row(int i)
    {
        var p = _skill!.Phases[i];
        string pose = p.Pixels != null ? "PNG" : p.Pose < 0 ? T("auto") : $"${p.Pose:X2}";
        string jump = p.Jump == SkillJump.None ? "" : "  /  " + T("jump" + (int)p.Jump);
        string hit = p.Attack == SkillAttack.None ? "" : "  /  " + _attack.GetItemText((int)p.Attack);
        string guard = p.Protected ? "  /  " + T("guard") : "";
        return $"{i + 1}.  {p.Steps} × {T("dir" + p.Direction)}  /  {T("speed")} {p.Speed}  /  {pose}{jump}{hit}{guard}";
    }

    private void Change()
    {
        if (_filling || _skill == null) return;
        _phases.SetItemText(_phase, Row(_phase));
        _status.Text = Conflict() ? T("conflict") : _skill.Characters == 0 ? T("unassigned") : T("dirty");
        Restart();
        Edited?.Invoke();
    }

    private bool Conflict() => _team!.CustomSkills.Any(s => s != _skill && (s.Name == _skill!.Name ||
        (s.Characters & _skill.Characters) != 0 && s.Buttons == _skill.Buttons && s.Direction == _skill.Direction &&
        s.WithBall == _skill.WithBall && s.InAir == _skill.InAir));

    private void UpdateJumpOptions()
    {
        bool launch = _skill!.Phases.Any(p => p.Jump != SkillJump.None);
        _start.SetItemDisabled(1, launch);
        _start.TooltipText = T(launch ? "clear_jump" : "air_hint");
        _jump.Disabled = _skill.InAir;
        _run.Visible = !_skill.InAir;
        _airPreview.Visible = _skill.InAir;
        _jump.TooltipText = T(_skill.InAir ? "air_hint" : "jump_hint");
    }

    private void RebuildPhases()
    {
        _phases.Clear();
        for (int i = 0; i < _skill!.Phases.Count; i++) _phases.AddItem(Row(i));
    }

    public void SelectPhase(int index)
    {
        ShowPhase(index);
        Restart();
    }

    private void ShowPhase(int index)
    {
        _phase = index;
        RevealPhase();
        _filling = true;
        _phases.Select(index);
        _phases.EnsureCurrentIsVisible();
        _steps.Value = Phase.Steps;
        _travel.Select(Array.IndexOf(Directions, Phase.Direction));
        _speed.Value = Phase.Speed;
        _jump.Select((int)Phase.Jump);
        _attack.Select((int)Phase.Attack);
        _guard.ButtonPressed = Phase.Protected;
        // Keep the preview in place when playback crosses into or out of an attack.
        _bounds.Visible = _skill!.Phases.Any(p => p.Attack != SkillAttack.None);
        _reach.Editable = _widthY.Editable = Phase.Attack != SkillAttack.None;
        _bounds.Modulate = _reach.Editable ? Colors.White : EditorTheme.Muted;
        _reach.Value = Phase.Reach;
        _widthY.Value = Phase.WidthY;
        _sound.Select((int)Phase.Sound);
        _effect.Select((int)Phase.Effect);
        UpdateJumpOptions();
        int last = _skill!.Phases.Count - 1;
        _up.Disabled = index == 0;
        _down.Disabled = index == last;
        _remove.Disabled = last == 0;
        _add.Disabled = last + 1 >= CustomSkill.MaxPhases;
        _pose.SetItemDisabled(_frames.Length + 1, Phase.Pixels == null);
        _pose.Select(Phase.Pixels != null ? _frames.Length + 1 : Array.IndexOf(_frames, Phase.Pose) + 1);
        _filling = false;
    }

    private void SetPose(int i)
    {
        if (i > _frames.Length) return;
        Phase.Pose = i == 0 ? -1 : _frames[i - 1];
        Phase.Pixels = null;
        Phase.Layers = null;
        _pose.Select(i);
        _pose.SetItemDisabled(_frames.Length + 1, true);
        Change();
    }

    private void NextPose(int d) => SetPose((_pose.Selected + d + _frames.Length + 1) % (_frames.Length + 1));

    private void Reorder(int index)
    {
        RebuildPhases();
        SelectPhase(index);
        Change();
    }

    public void DuplicatePhase()
    {
        if (_skill == null || _skill.Phases.Count >= CustomSkill.MaxPhases) return;
        _skill.Phases.Insert(_phase + 1, Phase.Copy());
        Reorder(_phase + 1);
    }

    public void RemovePhase()
    {
        if (_skill == null || _skill.Phases.Count <= 1) return;
        _skill.Phases.RemoveAt(_phase);
        Reorder(Math.Min(_phase, _skill.Phases.Count - 1));
    }

    private void Move(int d) => MovePhase(_phase, _phase + d);
}
