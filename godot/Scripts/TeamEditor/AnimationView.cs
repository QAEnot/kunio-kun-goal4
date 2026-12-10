using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.TeamEditor;

/// <summary>
/// E7.r: the animations of the character shown in <see cref="ArtEditorView"/>: every player state of the match (T358's animation
/// script 1C:$8200 by the movement index $0459, its direction variant by $046C, research/notes/T358-SPRITES.md "Frame choice"), played
/// by the interpreter's step and timer (<see cref="T358SpriteImage.Tick"/>) at 60 frames a second with the team's art, the kit and the
/// field player's or the goalkeeper's body; "Edit this frame" opens the shown frame in the canvas.
/// </summary>
public partial class AnimationView : VBoxContainer
{
    /// <summary>A state: movement index, the frames its script shows (in order, repeats kept once), whether it has direction variants.</summary>
    public sealed record State(int Index, IReadOnlyList<int> Frames, bool Directions);

    private const int Zoom = 3, Steps = 240;

    private readonly ArtEditorView _art;
    private readonly Strings _text;
    private readonly List<State> _states = new();
    private OptionButton _state = null!;
    private SpinBox _direction = null!;
    private CheckBox _keeper = null!;
    private Button _play = null!;
    private Label _info = null!;
    private PreviewCanvas _canvas = null!;
    private T358SpriteImage? _image;
    private int _script, _step, _timer, _frame = -1;
    private bool _playing = true;

    public AnimationView(ArtEditorView art, Strings text) { _art = art; _text = text; }

    /// <summary>The states with a script whose frames all have a record (built from the shown image).</summary>
    public IReadOnlyList<State> States => _states;

    /// <summary>The player frame shown now, or -1.</summary>
    public int Frame => _frame;

    public override void _Ready()
    {
        AddChild(new Label { Text = _text["editor.anim.title"] });
        _state = new OptionButton { CustomMinimumSize = new Vector2(220, 0) };
        _state.ItemSelected += _ => Restart();
        AddChild(_state);
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = _text["editor.anim.direction"] });
        _direction = new SpinBox { MinValue = 0, MaxValue = 7, Step = 1 };
        _direction.ValueChanged += _ => Restart();
        row.AddChild(_direction);
        AddChild(row);
        _keeper = new CheckBox { Text = _text["editor.anim.keeper"] };
        _keeper.Toggled += _ => _canvas.QueueRedraw();
        AddChild(_keeper);
        var buttons = new HBoxContainer();
        _play = new Button { Text = _text["editor.anim.pause"] };
        _play.Pressed += () => { _playing = !_playing; _play.Text = _text[_playing ? "editor.anim.pause" : "editor.anim.play"]; };
        buttons.AddChild(_play);
        var step = new Button { Text = _text["editor.anim.step"] };
        step.Pressed += () => { _playing = false; _play.Text = _text["editor.anim.play"]; Advance(); };
        buttons.AddChild(step);
        AddChild(buttons);
        var edit = new Button { Text = _text["editor.anim.edit"] };
        edit.Pressed += () => { if (!_art.ShowFrame(_frame)) _info.Text = _text["editor.anim.no_head"]; };
        AddChild(edit);
        _canvas = new PreviewCanvas(this) { CustomMinimumSize = new Vector2(TeamArtSheet.CellWidth, TeamArtSheet.CellHeight) * Zoom };
        AddChild(_canvas);
        _info = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(220, 0) };
        AddChild(_info);
        Refresh();
    }

    /// <summary>Rebuilds the state list when the image changed; redraws.</summary>
    public void Refresh()
    {
        if (_state == null) return;
        if (!ReferenceEquals(_image, _art.Image))
        {
            _image = _art.Image;
            Build();
        }
        _canvas.QueueRedraw();
    }

    private void Build()
    {
        _states.Clear();
        _state.Clear();
        if (_image == null) return;
        var pieces = new List<T358Piece>();
        for (int index = 0; index <= 0x5C; index++)                            // the movement indices of 06:803F
        {
            IReadOnlyList<int> frames;
            bool directions;
            try
            {
                frames = Run(_image, _image.PlayerScript(index, 0));
                directions = Enumerable.Range(1, 7).Any(d => _image.PlayerScript(index, d) != _image.PlayerScript(index, 0));
            }
            catch (Exception e) when (e is InvalidOperationException or IndexOutOfRangeException) { continue; }
            if (frames.Count == 0 || frames.Any(m => !_image.PlayerFrame(m, pieces))) continue;
            _states.Add(new State(index, frames, directions));
            _state.AddItem(_text.Format("editor.anim.state", $"{index:X2}", frames.Count) + (directions ? " ↻" : ""));
        }
        if (_states.Count > 0) _state.Select(0);
        Restart();
    }

    // The distinct frames a script shows in its first Steps ticks, in order.
    private static IReadOnlyList<int> Run(T358SpriteImage image, int script)
    {
        var frames = new List<int>();
        int step = 0, timer = 0;
        for (int t = 0; t < Steps; t++)
        {
            int m = image.Tick(script, ref step, ref timer);
            if (!frames.Contains(m)) frames.Add(m);
        }
        return frames;
    }

    private void Restart()
    {
        if (_image == null || _state.Selected < 0 || _state.Selected >= _states.Count) { _frame = -1; return; }
        State s = _states[_state.Selected];
        _direction.Editable = s.Directions;
        _script = _image.PlayerScript(s.Index, s.Directions ? (int)_direction.Value : 0);
        _step = _timer = 0;
        Advance();
    }

    private void Advance()
    {
        if (_image == null || _state.Selected < 0) return;
        _frame = _image.Tick(_script, ref _step, ref _timer);
        _info.Text = _text.Format("editor.anim.frame", $"{_frame:X2}", _step);
        _canvas.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_playing && IsVisibleInTree()) Advance();
    }

    internal ArtCell? Cell() =>
        _image != null && _art.Art is { } art && _frame >= 0 && !_art.Emblem
            ? TeamArtSheet.Layout(_image, art, _art.Body, _art.Character, _frame, _keeper.ButtonPressed) : null;

    internal Color Colour(int index) => _art.Colour(index);

    private partial class PreviewCanvas : Control
    {
        private readonly AnimationView _view;

        public PreviewCanvas(AnimationView view) { _view = view; }

        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.3f, 0.55f, 0.3f));
            if (_view.Cell() is not { } cell) return;
            for (int y = 1; y < TeamArtSheet.CellHeight; y++)
                for (int x = 1; x < TeamArtSheet.CellWidth; x++)
                {
                    int v = cell.Index[y * TeamArtSheet.CellWidth + x];
                    if (v != 0) DrawRect(new Rect2(x * Zoom, y * Zoom, Zoom, Zoom), _view.Colour(v));
                }
        }
    }
}
