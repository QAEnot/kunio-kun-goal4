using System;
using System.Linq;
using Godot;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.TeamEditor;

public partial class ArtEditorView
{
    // Player bases are two independent targets. Emblems and skill frames each have one base.
    private const int BaseLayer = -1, BodyLayer = -2;
    private int _layer = BaseLayer;
    private PixelLayers _drawing = new(), _skillLayers = new();
    private readonly byte[] _badgePreview = new byte[TeamArt.EmblemSize * TeamArt.EmblemSize];
    private OptionButton _layerChoice = null!;
    private Button _chooseHead = null!, _chooseBody = null!;
    private Button _resetBody = null!, _newLayer = null!, _lower = null!, _raise = null!;
    private CheckBox _eye = null!, _solo = null!, _keeper = null!;
    private MenuButton _layerActions = null!;
    private ConfirmationDialog _rename = null!;
    private LineEdit _layerName = null!;

    private bool Player => !_frameMode && !Emblem;
    internal bool Keeper => Player && _keeper.ButtonPressed;
    private bool Head => Player && _layer == BaseLayer;
    private PixelLayer? Active => (uint)_layer < _drawing.Layers.Count ? _drawing.Layers[_layer] : null;
    internal bool LayerHidden => Active is { Visible: false };
    internal byte[]? FrameLayers => _skillLayers.Layers.Count == 0 ? null : _skillLayers.EncodeFrame();
    private byte[]? Plane => Active?.Pixels ?? (_frameMode ? _skillLayers.Base :
        Emblem ? Art?.Emblem : _layer == BodyLayer ? _drawing.Base ?? _cell?.Body : null);

    private void BuildLayers()
    {
        var row = Put(this, new HFlowContainer());
        Put(row, new Label { Text = T("layer") });
        var group = new ButtonGroup();
        _chooseHead = Put(row, new Button { Text = T("head"), ToggleMode = true, ButtonGroup = group });
        _chooseBody = Put(row, new Button { Text = T("body"), ToggleMode = true, ButtonGroup = group });
        _chooseHead.Pressed += () => SelectLayer(BaseLayer);
        _chooseBody.Pressed += EditBody;
        _layerChoice = Put(row, new OptionButton { FitToLongestItem = false, CustomMinimumSize = new Vector2(158, 0) });
        _layerChoice.ItemSelected += i => SelectLayer((int)i - (Player ? 2 : 1));
        _newLayer = Button(row, "editor.art.add_layer", () => AddLayer());
        _eye = Put(row, new CheckBox { Text = T("visible"), TooltipText = T("visible_tip") });
        _eye.Toggled += SetLayerVisibility;
        _solo = Put(row, new CheckBox { Text = T("solo"), TooltipText = T("solo_tip") });
        _solo.Toggled += _ => { ResetSelection(); RedrawPicture(); };
        _lower = Put(row, new Button { Text = "↓", TooltipText = T("lower") });
        _raise = Put(row, new Button { Text = "↑", TooltipText = T("raise") });
        _lower.Pressed += () => MoveLayer(-1);
        _raise.Pressed += () => MoveLayer(1);
        _layerActions = Put(row, new MenuButton { Text = T("actions") });
        _resetBody = Button(row, "editor.art.reset_body", ResetBody);
        var menu = _layerActions.GetPopup();
        foreach (string key in new[] { "rename", "duplicate_layer", "merge_down", "delete_layer" })
            menu.AddItem(T(key));
        menu.IndexPressed += i =>
        {
            switch (i)
            {
                case 0 when Active != null:
                    _layerName.Text = Active.Name;
                    _rename.PopupCentered(new Vector2I(340, 114));
                    _layerName.GrabFocus();
                    _layerName.SelectAll();
                    break;
                case 1: AddLayer(true); break;
                case 2: MergeLayer(); break;
                case 3: DeleteLayer(); break;
            }
        };
        _keeper = Put(row, new CheckBox { Text = T("keeper"), TooltipText = T("keeper_tip") });
        _keeper.Toggled += SelectRole;
        _rename = Put(this, new ConfirmationDialog { Title = T("rename"), OkButtonText = T("apply"), CancelButtonText = T("cancel") });
        _layerName = Put(_rename, new LineEdit { MaxLength = 24 });
        _rename.RegisterTextEnter(_layerName);
        _rename.Confirmed += () => RenameLayer(_layerName.Text);
    }

    private void RefreshLayers()
    {
        _drawing = _frameMode ? _skillLayers : Art == null ? new PixelLayers() :
            Emblem ? Art.BadgeLayers : FrameId < 0 ? new PixelLayers() : Art.EditDrawing(Character, FrameId, Keeper);
        if (_layer >= _drawing.Layers.Count || !Player && _layer == BodyLayer) _layer = BaseLayer;
        _chooseHead.Visible = _chooseBody.Visible = Player && _drawing.Layers.Count == 0;
        _layerChoice.Visible = !_chooseBody.Visible;
        if (_chooseBody.Visible) (_layer == BodyLayer ? _chooseBody : _chooseHead).ButtonPressed = true;
        _layerChoice.Clear();
        if (Player) _layerChoice.AddItem(T("body"));
        _layerChoice.AddItem(T(Player ? "head" : "base"));
        foreach (var layer in _drawing.Layers)
            _layerChoice.AddItem((layer.Visible ? "" : "× ") + layer.Name);
        _layerChoice.Select(_layer + (Player ? 2 : 1));
        _keeper.Visible = Player;
        _eye.Visible = _raise.Visible = _lower.Visible = Active != null;
        _eye.SetPressedNoSignal(!LayerHidden);
        _solo.Visible = Player || _drawing.Layers.Count > 0;
        _layerActions.Visible = Active != null;
        _resetBody.Visible = _layer == BodyLayer;
        var menu = _layerActions.GetPopup();
        menu.SetItemDisabled(1, _drawing.Layers.Count >= PixelLayers.Limit);
        menu.SetItemDisabled(2, !CanMerge);
        if (_frameMode) _clearFrame.Text = T(_drawing.Layers.Count == 0 ? "reset_frame" : "clear_layer");
    }

    private void UpdateLayerButtons()
    {
        _resetBody.Disabled = !CanPaint || _drawing.Base == null;
        _newLayer.Disabled = !CanPaint || _drawing.Layers.Count >= PixelLayers.Limit;
        _layerChoice.Disabled = _keeper.Disabled = _solo.Disabled = _editing;
        _chooseHead.Disabled = _chooseBody.Disabled = _editing;
        _layerActions.Disabled = _eye.Disabled = !CanPaint;
        _lower.Disabled = !CanPaint || _layer <= 0;
        _raise.Disabled = !CanPaint || _layer + 1 >= _drawing.Layers.Count;
    }

    internal void SelectRole(bool keeper)
    {
        if (!Player || _editing) return;
        _keeper.SetPressedNoSignal(keeper);
        ResetSelection();
        _layer = BodyLayer;
        _solo.SetPressedNoSignal(false);
        Redraw();
    }

    internal void SelectLayer(int index)
    {
        if (_editing || index < (Player ? BodyLayer : BaseLayer) || index >= _drawing.Layers.Count) return;
        ResetSelection();
        _layer = index;
        _info.Text = "";
        Redraw();
    }

    internal void EditBody() => SelectLayer(BodyLayer);

    private void AlterLayers(Action change)
    {
        if (!CanPaint || _inStroke) return;
        ResetSelection();
        Push();
        change();
        Edited();
    }

    internal void AddLayer(bool duplicate = false)
    {
        if (_drawing.Layers.Count >= PixelLayers.Limit || duplicate && Active == null) return;
        AlterLayers(() =>
        {
            int n = 1;
            string name;
            do name = _text.Format("editor.art.layer_number", n++); while (_drawing.Layers.Any(l => l.Name == name));
            var pixels = duplicate ? Active!.Pixels.ToArray() : new byte[PictureWidth * PictureHeight];
            _layer = Active == null ? _drawing.Layers.Count : _layer + 1;
            _drawing.Layers.Insert(_layer, new PixelLayer(name, pixels));
        });
    }

    internal void RenameLayer(string name)
    {
        name = name.Trim();
        if (Active == null || name.Length is 0 or > 24 || name.Any(char.IsControl) || name == Active.Name) return;
        AlterLayers(() => Active!.Name = name);
    }

    internal void SetLayerVisibility(bool visible)
    {
        if (Active != null && Active.Visible != visible) AlterLayers(() => Active!.Visible = visible);
    }

    internal void MoveLayer(int delta)
    {
        int target = _layer + delta;
        if (Active == null || (uint)target >= _drawing.Layers.Count || target == _layer) return;
        AlterLayers(() =>
        {
            var layer = Active!;
            _drawing.Layers.RemoveAt(_layer);
            _drawing.Layers.Insert(target, layer);
            _layer = target;
        });
    }

    internal void DeleteLayer()
    {
        if (Active == null) return;
        AlterLayers(() => { _drawing.Layers.RemoveAt(_layer); _layer--; });
    }

    // Merging a pose overlay into shared head tiles would affect unrelated poses.
    private bool CanMerge => Active is { Visible: true } &&
        (_layer > 0 ? _drawing.Layers[_layer - 1].Visible : !Player);

    internal void MergeLayer()
    {
        if (!CanMerge) return;
        AlterLayers(() =>
        {
            var layer = Active!;
            _drawing.Layers.RemoveAt(_layer);
            _layer--;
            layer.PaintOver(Plane!);
        });
    }

    internal void ResetBody()
    {
        if (Player && _drawing.Base != null) AlterLayers(() => _drawing.Base = null);
    }

    private int LayerSlot(int k)
    {
        if (Plane is { } pixels) return pixels[k];
        if (_cell == null || _cell.Head[k] < 0) return 0;
        int i = _cell.Head[k];
        return Art!.HeadPixel(Character, i >> 6, i >> 3 & 7, i & 7);
    }

    private void RefreshComposite()
    {
        if (_frameMode && FramePixels != null)
        {
            _skillLayers.Base!.CopyTo(FramePixels, 0);
            _skillLayers.Overlay(FramePixels);
        }
        else if (Emblem && Art != null)
        {
            Art.Emblem.CopyTo(_badgePreview, 0);
            Art.BadgeLayers.Overlay(_badgePreview);
        }
    }
}
