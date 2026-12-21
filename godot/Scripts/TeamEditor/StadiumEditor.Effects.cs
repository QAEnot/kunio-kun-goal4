using System;
using Godot;
using Kunio.Game.Content.Packs;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private readonly VBoxContainer _effects = new();
    private readonly SpinBox _effectSpeed = new() { MinValue = 1, MaxValue = 10 };
    private readonly SpinBox _density = new() { MinValue = 1, MaxValue = 10 };
    private readonly OptionButton _effectSide = Choice();
    private readonly CheckBox _goalOnly = new();
    private readonly Label _densityLabel = new(), _effectHint = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };

    private void BuildEffectTools()
    {
        _clothTools.AddChild(_effects);
        Options(_effectSide, _ => ChangeEffect(), L("Любой гол", "Any goal"), L("Гол хозяев", "Home goal"), L("Гол гостей", "Away goal"));
        _effects.AddChild(_effectSide);
        _goalOnly.Text = L("Только после гола", "Only after a goal");
        _effects.AddChild(_goalOnly);
        _goalOnly.Toggled += _ => ChangeEffect();
        _densityLabel.Text = L("Плотность", "Density");
        Row(_effects, new Label { Text = L("Скорость", "Speed") }, _effectSpeed, _densityLabel, _density);
        _effectSpeed.ValueChanged += _ => ChangeEffect();
        _density.ValueChanged += _ => ChangeEffect();
        _effects.AddChild(_effectHint);
    }

    private void ChangeEffect()
    {
        if (_syncCloth || SelectedObject is not { Effect: not null } item) return;
        var fx = new StadiumEffect(_effectSide.Selected - 1, (int)_effectSpeed.Value, (int)_density.Value,
            item.Kind == StadiumObjectKind.Smoke && _goalOnly.ButtonPressed);
        Replace(item with { Effect = fx });
        _effectSide.Visible = item.Kind != StadiumObjectKind.Smoke || fx.GoalOnly;
        _play.ButtonPressed = true;
    }

    private void SyncEffect(StadiumObject? item)
    {
        _effects.Visible = item?.Effect != null;
        if (item?.Effect is not { } fx) return;
        _effectSpeed.Value = fx.Speed;
        _density.Value = fx.Density;
        _density.Visible = _densityLabel.Visible = item.Kind != StadiumObjectKind.Drum;
        _effectSide.Selected = fx.Side + 1;
        _effectSide.Visible = item.Kind != StadiumObjectKind.Smoke || fx.GoalOnly;
        _goalOnly.Visible = item.Kind == StadiumObjectKind.Smoke;
        _goalOnly.ButtonPressed = fx.GoalOnly;
        _effectHint.Text = item.Kind switch
        {
            StadiumObjectKind.Drum => L("После гола барабан ускоряется.", "The drum speeds up after a goal."),
            StadiumObjectKind.Confetti => L("Залп после гола. В просмотре повторяется.", "A burst after a goal. Preview repeats."),
            _ => L("Дым поднимается от нижнего края.", "Smoke rises from the bottom edge.")
        };
    }

    private static bool AnimateExample(StadiumSkin skin, StadiumObject? item, long tick)
    {
        int side = Math.Max(0, item?.Effect?.Side ?? item?.Crowd?.Side ?? 0);
        int goal = item?.Effect != null ? (int)(tick % 156) : -1;
        skin.ShowBoards(tick / 60);
        return skin.ShowDecorations(tick, goal, side) |
            skin.ShowCrowd(goal is >= 0 and < 120 ? StadiumSkin.Reaction.Goal : StadiumSkin.Reaction.Idle, side, tick);
    }
}
