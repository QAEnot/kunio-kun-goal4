using System;
using System.Linq;
using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Boot;
using Kunio.Game.Audio;
using Kunio.Game.Content.Packs;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private readonly CheckBox _audible = new(), _withTrack = new();
    private readonly SpinBox _roar = Volume(), _chant = Volume(), _drums = Volume();
    private readonly OptionButton _cue = Choice();
    private readonly Label _soundHint = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    private Button _listen = null!, _trigger = null!;
    private MenuMusic? _audition;
    private StadiumSkin? _soundSkin;
    private long _origin, _celebration = -1;
    private int _scorer;
    private bool _syncSound;

    private static SpinBox Volume() => new() { MaxValue = 100, Suffix = "%" };

    private void BuildSound(Node inspector, ScrollContainer scroll, Button jump)
    {
        void Level(SpinBox spin, string ru, string en)
        {
            Row(inspector, new Label { Text = L(ru, en), SizeFlagsHorizontal = SizeFlags.ExpandFill }, spin);
            spin.ValueChanged += _ => ChangeSound();
        }

        _audible.Text = L("Звук трибун", "Stadium sound");
        inspector.AddChild(_audible);
        _audible.Toggled += _ => ChangeSound();
        Level(_roar, "Гул и реакции", "Crowd and reactions");
        Level(_chant, "Скандирования", "Chants");
        Level(_drums, "Барабаны", "Drums");
        _withTrack.Text = L("С музыкой стадиона", "Include stadium music");
        var controls = Row(inspector);
        _listen = AddButton(controls, L("Слушать", "Listen"), () =>
        {
            if (_audition != null) StopSound();
            else Try(StartSound);
        });
        controls.AddChild(_withTrack);
        _withTrack.Toggled += _ => { if (!_syncSound && _audition != null) Try(StartSound); };
        Options(_cue, _ => { }, L("Удар", "Shot"), L("Сейв", "Save"), L("Штанга", "Post"),
            L("Гол хозяев", "Home goal"), L("Гол гостей", "Away goal"));
        _cue.Selected = 3;
        _trigger = AddButton(Row(inspector, _cue), L("Проверить", "Test"), () => Try(Trigger));
        inspector.AddChild(_soundHint);
        inspector.AddChild(new HSeparator());
        jump.Pressed += () =>
        {
            scroll.EnsureControlVisible(_audible);
            scroll.EnsureControlVisible(_soundHint);
        };
        VisibilityChanged += () => { if (!IsVisibleInTree()) StopSound(); };
        TreeExiting += StopSound;
    }

    private void SyncSound()
    {
        _syncSound = true;
        var sound = _draft.Sound;
        _audible.ButtonPressed = sound.Enabled;
        _roar.Value = sound.Crowd;
        _chant.Value = sound.Chant;
        _drums.Value = sound.Drum;
        bool drums = _draft.Objects.Any(o => !o.Hidden && o.Kind == StadiumObjectKind.Drum);
        _roar.Editable = _chant.Editable = sound.Enabled;
        _drums.Editable = sound.Enabled && drums;
        _listen.Disabled = _trigger.Disabled = _cue.Disabled = !sound.Enabled;
        _withTrack.Disabled = !sound.Enabled || _track.Selected <= 0 ||
            !Soundtrack.Library.Tracks.ContainsKey(_tracks[_track.Selected]);
        if (_withTrack.Disabled) _withTrack.ButtonPressed = false;
        int level = Soundtrack.Preferences.Stands;
        _soundHint.Text = L($"Общая громкость трибун в «Музыке» — {level}%.", $"Stands volume in Music is {level}%.") +
            (drums ? "" : L(" Для ритма добавьте объект «Барабан».", " Add a Drum object for percussion."));
        _syncSound = false;
    }

    private void ChangeSound()
    {
        if (_syncSound || _filling) return;
        var next = new StadiumAmbience(_audible.ButtonPressed, (int)_roar.Value, (int)_chant.Value, (int)_drums.Value);
        if (next == _draft.Sound) return;
        Snapshot();
        _draft = _draft with { Ambience = next };
        if (!next.Enabled) StopSound();
        _audition?.Mixer?.Supporters?.SetLevels(next.Crowd, next.Chant, next.Drum);
        _dirty = true;
        Buttons();
        SyncSound();
    }

    private void StartSound()
    {
        StopScene();
        StopSound();
        _play.ButtonPressed = false;
        StopCrowd();
        _soundSkin = StadiumChoice.Skin(_draft);
        _audition = MenuMusic.Get(this);
        _scorer = 0;
        _audition.Play(0, _withTrack.ButtonPressed ? _tracks[_track.Selected] : "");
        _audition.Mixer!.UseStadium(_draft.Sound);
        _origin = _audition.Frames;
        _celebration = -1;
        _audition.PreviewFrame = SoundFrame;
        _listen.Text = L("Стоп", "Stop");
    }

    private void Trigger()
    {
        if (_audition == null) StartSound();
        _scorer = _cue.Selected == 4 ? 1 : 0;
        var reaction = (StadiumSynth.Reaction)Math.Min(3, _cue.Selected);
        _celebration = reaction == StadiumSynth.Reaction.Goal ? _audition!.Frames : -1;
        _audition!.Mixer!.Supporters!.React(reaction, preview: true);
    }

    private void SoundFrame(long frame)
    {
        if (_soundSkin == null) return;
        long tick = frame - _origin;
        int goal = _celebration >= 0 && frame - _celebration < 120 ? (int)(frame - _celebration) : -1;
        _soundSkin.ShowBoards(tick / 60);
        _pending |= tick % 60 == 0;
        _pending |= _soundSkin.ShowCrowd(goal < 0 ? StadiumSkin.Reaction.Idle : StadiumSkin.Reaction.Goal, _scorer, tick);
        _pending |= _soundSkin.ShowDecorations(tick, goal, _scorer);
        if (_soundSkin.DrumStrike) _audition!.Mixer!.Supporters!.Strike();
    }

    private void SmokeSound()
    {
        if (!_audible.ButtonPressed || !_drums.Editable) throw new InvalidOperationException("Missing drum controls");
        _chant.Value = 33;
        Restore(_undo, _redo);
        if (_draft.Sound.Chant != 45) throw new InvalidOperationException("Stadium level undo");
        Restore(_redo, _undo);
        _cue.Selected = 4;
        Trigger();
        var samples = new float[800];
        for (int i = 0; i < 32; i++)
        {
            SoundFrame(_origin + i);
            Array.Clear(samples);
            _audition!.Mixer!.Render(samples);
        }
        if (!samples.Any(v => Math.Abs(v) > 0.001f)) throw new InvalidOperationException("Silent supporters");
        _roar.Value = _drums.Value = _chant.Value = 0;
        Array.Clear(samples);
        _audition!.Mixer!.Render(samples);
        if (samples.Any(v => v != 0)) throw new InvalidOperationException("Stadium levels");
        _audible.ButtonPressed = false;
        if (_audition != null || _draft.Sound.Enabled) throw new InvalidOperationException("Stadium stop");
        GD.Print("KUNIO SMOKE AMBIENCE preview, goal, independent levels, undo and stop OK");
    }

    private void StopSound()
    {
        if (_audition == null) return;
        _audition.PreviewFrame = null;
        _audition = null;
        _soundSkin = null;
        MenuMusic.Stop();
        _listen.Text = L("Слушать", "Listen");
        _pending = true;
    }
}
