using System;
using System.Linq;
using Godot;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private readonly ItemList _layers = new()
    {
        SelectMode = ItemList.SelectModeEnum.Multi, CustomMinimumSize = new Vector2(0, 144),
        MaxColumns = 1, AllowReselect = true
    };
    private readonly LineEdit _layerName = new() { MaxLength = StadiumLayers.MaxName, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private Button _hideLayer = null!, _lockLayer = null!, _groupLayer = null!, _renameLayer = null!, _removeLayer = null!;
    private readonly Label _layerHint = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    private readonly LineEdit _groupName = new() { MaxLength = StadiumLayers.MaxName, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private HBoxContainer _groupRow = null!;
    private bool _fromList;

    private void BuildLayers()
    {
        _objects.AddChild(new Label { Text = L("Слои   •   верхние в начале списка", "Layers   •   topmost first") });
        _objects.AddChild(_layers);
        _layers.MultiSelected += (row, selected) =>
        {
            if (_syncing) return;
            _fromList = true;
            int current = selected ? (int)row : _layers.GetSelectedItems().LastOrDefault(-1);
            SelectItem(current < 0 ? -1 : _indices[^(current + 1)]);
            _fromList = false;
        };
        var buttons = Row(_objects);
        _hideLayer = AddButton(buttons, "", () => ChangeLayers(o => o with { Hidden = !o.Hidden }));
        _lockLayer = AddButton(buttons, "", () => ChangeLayers(o => o with { Locked = !o.Locked }));
        _groupLayer = AddButton(buttons, "", ToggleGroup);
        _objects.AddChild(_layerHint);
        _layerName.PlaceholderText = L("Название слоя", "Layer name");
        _renameLayer = AddButton(Row(_objects, _layerName), L("Назвать", "Rename"), RenameLayer);
        _layerName.TextSubmitted += _ => RenameLayer();
        _groupRow = Row(_objects, _groupName);
        AddButton(_groupRow, L("Имя группы", "Name group"), RenameGroup);
        _groupName.TextSubmitted += _ => RenameGroup();
    }

    private int[] Members => SelectedObject == null ? [] : StadiumLayers.Members(_draft.Objects, _selectedObject);
    private int[] PickedLayers() => _layers.GetSelectedItems().Select(i => _indices[^(i + 1)]).ToArray();

    private string LayerTitle(StadiumObject item)
    {
        string type = item.Animation is { } clip ? L($"Анимация × {clip.Frames.Length}", $"Animation × {clip.Frames.Length}") :
            item.Kind == StadiumObjectKind.Banner && item.Cloth != null ? L("Растяжка", "Fabric banner") :
            item.Picture is { } pic ? $"PNG {pic.Width} × {pic.Height}" : _kind.GetItemText((int)item.Kind);
        return (item.Timeline == null ? "" : L("[Шкала] ", "[Timed] ")) + (item.Hidden ? L("[Скрыт] ", "[Hidden] ") : "") + (item.Locked ? L("[Замок] ", "[Locked] ") : "") +
            (item.Group == null ? "" : item.Group + " / ") + (item.Name == null ? type : $"{item.Name} · {type}");
    }

    private void SyncLayers()
    {
        var item = SelectedObject;
        if (!_fromList)
        {
            _layers.DeselectAll();
            if (item != null)
            {
                _layers.Select(_indices.Count - 1 - _indices.IndexOf(_selectedObject));
                _layers.EnsureCurrentIsVisible();
            }
        }
        bool multi = _layers.GetSelectedItems().Length > 1;
        bool editable = item is { Locked: false } && !multi;
        _properties.Visible = editable;
        _storeObject.Disabled = item == null;
        _collectPicture.Visible = editable && item?.Picture != null;
        _hideLayer.Text = item?.Hidden == true ? L("Показать", "Show") : L("Скрыть", "Hide");
        _lockLayer.Text = item?.Locked == true ? L("Открыть", "Unlock") : L("Замок", "Lock");
        _hideLayer.Disabled = _lockLayer.Disabled = item == null || multi;
        _groupLayer.Text = item?.Group == null ? L("В группу", "Group") : L("Разделить", "Ungroup");
        _groupLayer.Disabled = item == null || (item.Group == null
            ? StadiumLayers.GroupOrder(_draft.Objects, PickedLayers()) == null : !editable);
        _layerName.Editable = editable;
        _layerName.Text = item?.Name ?? "";
        _renameLayer.Disabled = !editable;
        _groupRow.Visible = editable && item?.Group != null;
        _groupName.Text = item?.Group ?? "";
        _layerHint.Text = multi ? L("Выберите свободные слои без замка и нажмите «В группу».",
            "Select unlocked, ungrouped layers, then Group.") :
            item?.Group != null ? L($"Группа из {Members.Length}. Движение, порядок, копия и удаление общие.",
                $"Group of {Members.Length}. Move, reorder, copy and remove together.") :
            L("Ctrl или Shift — выбрать несколько слоёв.", "Ctrl or Shift selects multiple layers.");
        _duplicateObject.Disabled = !editable || _draft.Objects.Length + Members.Length > StadiumFile.MaxObjects;
        _removeLayer.Text = item?.Group == null ? L("Убрать", "Remove") : L("Убрать группу", "Remove group");
        _lower.Disabled = !editable || StadiumLayers.Order(_draft.Objects, _selectedObject, -1) == null;
        _raise.Disabled = !editable || StadiumLayers.Order(_draft.Objects, _selectedObject, 1) == null;
    }

    private void RenameGroup()
    {
        if (SelectedObject is not { Group: not null, Locked: false } item || !_groupRow.Visible) return;
        string name = _groupName.Text.Trim();
        if (name == item.Group) return;
        if (!StadiumLayers.ValidName(name) || _draft.Objects.Any(o => o.Stands == Stands && o.Group == name))
        {
            Message(L("Введите свободное имя группы.", "Choose a unique group name."));
            return;
        }
        ChangeLayers(o => o with { Group = name });
    }

    private void RenameLayer()
    {
        if (SelectedObject is not { Locked: false } item || _renameLayer.Disabled) return;
        string? value = _layerName.Text.Trim();
        if (value.Length == 0) value = null;
        if (!StadiumLayers.ValidName(value)) return;
        Replace(item with { Name = value });
        RefreshObjects();
    }

    private void ChangeLayers(Func<StadiumObject, StadiumObject> edit)
    {
        if (SelectedObject == null) return;
        Snapshot();
        foreach (int i in Members) _draft.Objects[i] = edit(_draft.Objects[i]);
        RefreshObjects();
        Edit();
    }

    private string FreeGroup()
    {
        int n = 1;
        string prefix = L("Группа ", "Group ");
        while (_draft.Objects.Any(o => o.Stands == Stands && o.Group == prefix + n)) n++;
        return prefix + n;
    }

    private void ToggleGroup()
    {
        if (_groupLayer.Disabled) return;
        if (SelectedObject?.Group != null) { ChangeLayers(o => o with { Group = null }); return; }
        var picked = PickedLayers();
        var order = StadiumLayers.GroupOrder(_draft.Objects, picked);
        if (order == null) return;
        string group = FreeGroup();
        Snapshot();
        bool hidden = picked.All(i => _draft.Objects[i].Hidden);
        foreach (int i in picked) _draft.Objects[i] = _draft.Objects[i] with { Group = group, Hidden = hidden };
        ApplyOrder(order);
    }

    private void ApplyOrder(int[] order)
    {
        _draft = _draft with { Objects = order.Select(i => _draft.Objects[i]).ToArray() };
        _selectedObject = Array.IndexOf(order, _selectedObject);
        RefreshObjects();
        Edit();
    }

    private void DuplicateObject()
    {
        if (SelectedObject is not { Locked: false } item || _duplicateObject.Disabled) return;
        var ids = Members;
        var items = _draft.Objects;
        var (dx, dy) = StadiumLayers.ClampMove(items, ids, 12, 12);
        string? group = item.Group == null ? null : FreeGroup();
        var copies = ids.Select(i => items[i].Copy() with { Group = group, X = items[i].X + dx, Y = items[i].Y + dy });
        Snapshot();
        _selectedObject = items.Length + Array.IndexOf(ids, _selectedObject);
        _draft = _draft with { Objects = items.Concat(copies).ToArray() };
        RefreshObjects();
        Edit();
    }

    private void RemoveObject()
    {
        if (SelectedObject is not { Locked: false }) return;
        var ids = Members;
        Snapshot();
        _draft = _draft with { Objects = _draft.Objects.Where((_, i) => !ids.Contains(i)).ToArray() };
        _selectedObject = -1;
        RefreshObjects();
        Edit();
    }

    private void Reorder(int delta)
    {
        if (SelectedObject == null || StadiumLayers.Order(_draft.Objects, _selectedObject, delta) is not { } order) return;
        Snapshot();
        ApplyOrder(order);
    }
}
