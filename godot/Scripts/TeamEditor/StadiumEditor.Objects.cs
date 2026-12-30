using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Game.Content.Packs;
using Kunio.Client.Boot;
using Kunio.Client.Video;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private readonly VBoxContainer _paintTools = new(), _objects = new() { Visible = false }, _properties = new();
    private readonly OptionButton _kind = Choice(), _badgeTeam = Choice();
    private readonly OptionButton _inkRole = new();
    private readonly ColorRect _objectColour = new() { CustomMinimumSize = new Vector2(32, 0) };
    private readonly LineEdit _caption = new() { MaxLength = StadiumObject.MaxText, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly SpinBox[] _bounds = { new(), new(), new(), new() };
    private readonly List<int> _indices = new();
    private Button _clearPaint = null!;
    private HBoxContainer _pngTools = null!;
    private Label _paintHint = null!;
    private Button _addObject = null!, _duplicateObject = null!, _raise = null!, _lower = null!;
    private HBoxContainer _colours = null!, _badgeRow = null!, _captionRow = null!;
    private int _selectedObject = -1;
    private StadiumObject? SelectedObject => _selectedObject >= 0 && _selectedObject < _draft.Objects.Length &&
        _draft.Objects[_selectedObject].Stands == Stands ? _draft.Objects[_selectedObject] : null;
    private bool _syncing, _resizing, _dragStarted;
    private Vector2I _dragPoint;
    private StadiumObject? _dragStart;

    // Exercise the same match compositor as the client with the saved design.
    private static void SmokeObjectMatch(StadiumFile file)
    {
        var config = new MatchConfig(1, 0, surface: FieldSurface.Grass);
        var rom = KunioSession.Prg!;
        var ram = MatchStarter.Start(config, rom, 0x2468).Ram.ToArray();
        var p = new ClassicPresentation(KunioSession.Chr!)
        {
            Field = new FieldLayer(), Sprites = new SpriteLayer(), Stadium = KunioSession.Stadium,
            StadiumSkin = StadiumChoice.Skin(file)
        };
        p.InterruptsFromState(ram);
        p.StepState.ViewRule = ClassicViewRule.Wide;
        p.StepState.Rules = new MatchRules(config);
        var hud = Settings.ClientText.Hud(new Settings.SettingsStore().Load());
        ModernView.Attach(p, hud);
        if (KunioSession.SpriteImage is { } sprites && KunioSession.Palette is { } palette)
            p.Sprites.Players = T358Players.WithDefaultKits(sprites, palette);
        var pads = new byte[4];
        const int width = ModernView.WideWidth, height = ModernView.WideHeight;
        var pixels = new byte[width * height];
        bool field = false, stands = false, changed = false;
        byte[]? firstCrowd = null;
        bool motion = false;
        var flagSeams = new HashSet<int>();
        var bannerSeams = new HashSet<int>();
        for (int step = 0; step < 80 && !changed; step++)
        {
            if (step == 18) new ClassicMatchEditor(ram).SetSubscreen(7);
            p.Step(ram, rom, pads, frame =>
            {
                bool kickoff = step == 14 && p.FieldViewRendered && !field;
                bool secondSlide = p.Frames > 120;
                bool halftime = p.StadiumRendered && p.State.Palette[0] == 0x0F && p.State.Palette[1] == 0x30 &&
                    (secondSlide ? !changed : !stands);
                if (p.StadiumRendered && p.State.Palette[1] == 0x30)
                {
                    var skin = p.StadiumSkin!;
                    var flag = file.Objects[4];
                    var cloth = file.Objects[2];
                    // Sample the colour seam near the free end, away from the central badge.
                    flagSeams.Add(Enumerable.Range(0, 10).Count(j =>
                        skin.StandPixel(flag.X + 60, flag.Y + 21 + j, 0, 0x30) == flag.Secondary - 1));
                    bannerSeams.Add(Enumerable.Range(0, 7).First(j =>
                        skin.StandPixel(cloth.X + 128, cloth.Y + j, 0, 0x30) == cloth.Secondary - 1));
                }
                if (p.StadiumRendered && p.State.Palette[1] == 0x30 && !motion)
                {
                    var skin = p.StadiumSkin!;
                    firstCrowd ??= new byte[48 * 14];
                    for (int i = 0; i < firstCrowd.Length; i++)
                    {
                        byte colour = skin.StandPixel(i % 48, i / 48, 0, 0x30);
                        if (firstCrowd[i] != 0 && firstCrowd[i] != colour + 1) motion = true;
                        firstCrowd[i] = (byte)(colour + 1);
                    }
                }
                if (!kickoff && !halftime) return;
                ModernView.Compose(p, frame, pixels, hud);
                if (kickoff) field = true;
                if (halftime)
                {
                    if (pixels.Count(c => c == file.Objects[3].Primary - 1) < 4000)
                        throw new InvalidOperationException("Stadium banner missing in match");
                    var logo = file.Objects[6];
                    int x = logo.X + 9 - p.StadiumScrollX + (width - 256) / 2;
                    int y = logo.Y - p.StadiumScrollY - ModernView.PillarboxTop;
                    if (pixels[y * width + x] != logo.Picture!.Pixels.Span[6] - 1)
                        throw new InvalidOperationException("PNG missing on half-time board");
                    var board = file.Objects[3];
                    var expected = board.BannerPixels(Settings.ClientText.Font(), secondSlide ? 1 : 0);
                    int left = (width - 256) / 2 + board.X - p.StadiumScrollX;
                    int top = board.Y - p.StadiumScrollY - ModernView.PillarboxTop;
                    // Middle of the banner is clear of the two fixed logos and the figures below.
                    for (int row = 10; row < 38; row++)
                    for (int col = 64; col < 192; col++)
                        if (pixels[(top + row) * width + left + col] != expected[row * board.Width + col] - 1)
                            throw new InvalidOperationException($"Board frame {p.Frames} at {col},{row}");
                    if (secondSlide) changed = true;
                    else stands = true;
                }
                if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is not { } dir) return;
                var rgb = new byte[pixels.Length * 3];
                new NesPalette(KunioSession.Palette!).ToRgb(pixels, rgb, p.Sprites.Palettes?.Colours.ToArray());
                using var image = Image.CreateFromData(width, height, false, Image.Format.Rgb8, rgb);
                image.SavePng(System.IO.Path.Combine(dir, kickoff ? "stadium-kickoff.png" : secondSlide ? "stadium-ad.png" : "stadium-break.png"));
            });
        }
        if (flagSeams.Count < 2 || bannerSeams.Count < 2) throw new InvalidOperationException("Frozen match fabric");
        GD.Print("KUNIO SMOKE CLOTH flag and banner motion at half-time OK");
        if (!motion) throw new InvalidOperationException("Frozen half-time crowd");
        GD.Print("KUNIO SMOKE CROWD motion during a match break OK");
        if (!field || !stands || !changed) throw new InvalidOperationException($"Stadium match {field}/{stands}/{changed}");
    }

    private void BuildObjects(VBoxContainer inspector)
    {
        inspector.AddChild(_objects);
        foreach (var label in new[] { L("Эмблема", "Emblem"), L("Баннер", "Banner"), L("Флаг", "Flag"), L("Сектор трибун", "Fan section"), L("Растяжка", "Fabric banner"),
            L("Барабан", "Drum"), L("Дым", "Smoke"), L("Конфетти", "Confetti"), L("Анимация", "Animation") })
            _kind.AddItem(label);
        var addRow = Row(_objects, _kind);
        _addObject = AddButton(addRow, L("+ Добавить", "+ Add"), () =>
        {
            if (_kind.Selected == 4) AddObject(StadiumObjectKind.Banner, fabric: true);
            else AddObject((StadiumObjectKind)_kind.Selected);
        });
        BuildPresetButtons();
        BuildGalleryButtons();
        BuildAnimationButtons();
        BuildLayers();
        _objects.AddChild(_properties);
        var actions = Row(_properties);
        _duplicateObject = AddButton(actions, L("Копия", "Copy"), DuplicateObject);
        _lower = AddButton(actions, "↓", () => Reorder(-1));
        _lower.TooltipText = L("На слой ниже", "Send backward");
        _raise = AddButton(actions, "↑", () => Reorder(1));
        _raise.TooltipText = L("На слой выше", "Bring forward");
        _removeLayer = AddButton(actions, L("Убрать", "Remove"), RemoveObject);
        BuildPictureTools(addRow);
        _badgeRow = Row(_properties, new Label { Text = L("Команда", "Team") }, _badgeTeam);
        _badgeTeam.ItemSelected += i =>
        {
            if (_syncing || SelectedObject is not { } item) return;
            Replace(item with { Team = _teams[(int)i], Badge = null });
        };
        BuildCrowdTools();
        BuildBoardTools();
        _captionRow = Row(_properties, new Label { Text = L("Текст", "Text") }, _caption);
        _caption.TextChanged += EditCaption;
        for (int i = 0; i < 4; i += 2)
        {
            var row = Row(_properties);
            for (int j = i; j < i + 2; j++)
            {
                var value = _bounds[j];
                row.AddChild(new Label { Text = new[] { "X", "Y", L("Ш", "W"), L("В", "H") }[j] });
                row.AddChild(value);
                value.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                value.MinValue = j < 2 ? 0 : StadiumObject.MinSize;
                value.ValueChanged += _ =>
                {
                    if (_syncing || SelectedObject is not { } item) return;
                    Replace(item with { X = (int)_bounds[0].Value, Y = (int)_bounds[1].Value,
                        Width = (int)_bounds[2].Value, Height = (int)_bounds[3].Value });
                    SyncBounds();
                };
            }
        }
        Options(_inkRole, _ => ShowInk(), L("Основной цвет", "Primary colour"), L("Второй цвет", "Secondary colour"));
        _colours = Row(_properties, _inkRole, _objectColour);
        _objects.AddChild(new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = L("Тяните объект мышью. Синий угол меняет размер. Выбор из списка позволяет редактировать перекрытые объекты.",
                "Drag to move. Drag the blue corner to resize. Select hidden objects from the list.") });
        _canvas.SelectObject = BeginMove;
        _canvas.TransformObject = MoveObject;
    }

    private void ObjectMode(bool enabled)
    {
        _canvas.ObjectMode = enabled;
        _paintTools.Visible = _clearPaint.Visible = _pngTools.Visible = _paintHint.Visible = !enabled;
        _objects.Visible = enabled;
        RefreshObjects();
    }

    private void LayerChanged()
    {
        _selectedObject = -1;
        RefreshObjects();
        _pending = true;
    }

    private void RefreshObjects()
    {
        SyncSound();
        _syncing = true;
        _indices.Clear();
        _layers.Clear();
        for (int i = 0; i < _draft.Objects.Length; i++)
            if (_draft.Objects[i].Stands == Stands) _indices.Add(i);
        foreach (int i in Enumerable.Reverse(_indices))
        {
            string label = LayerTitle(_draft.Objects[i]);
            _layers.AddItem(label);
            _layers.SetItemTooltip(_layers.ItemCount - 1, label);
        }
        _addObject.Disabled = _addPng.Disabled = _draft.Objects.Length >= StadiumFile.MaxObjects;
        _syncing = false;
        SelectItem(SelectedObject != null ? _selectedObject : _indices.LastOrDefault(-1));
    }

    private void SelectItem(int index)
    {
        StopScene();
        _syncing = true;
        int page = index == _selectedObject ? _page : 0;
        if (index != _selectedObject)
        {
            _reaction.Selected = 0;
            _frameIndex = 0;
            _drawFan.ButtonPressed = false;
        }
        _selectedObject = index;
        SelectSlide(page);
        SyncCrowd();
        SyncLayers();
        SyncAnimationButtons();
        if (SelectedObject is { } item)
        {
            _badgeRow.Visible = item.Kind is StadiumObjectKind.Emblem or StadiumObjectKind.Flag;
            _pictureTools.Visible = item.Picture != null;
            _colours.Visible = item.Kind != StadiumObjectKind.Emblem && item.Picture == null && item.Animation == null;
            _badgeTeam.Clear();
            _badgeTeam.AddItem(L("Без эмблемы", "No emblem"));
            _badgeTeam.SetItemDisabled(0, item.Kind == StadiumObjectKind.Emblem);
            for (int i = 1; i < _teams.Count; i++) _badgeTeam.AddItem(_team.GetItemText(i));
            _badgeTeam.Selected = _teams.IndexOf(item.Team);
            if (item.Badge != null)
            {
                _badgeTeam.AddItem(L("Из архива • ", "Archived • ") + item.Team);
                _badgeTeam.Selected = _teams.Count;
                _badgeTeam.SetItemDisabled(_teams.Count, true);
            }
            else if (_badgeTeam.Selected < 0) _badgeTeam.Text = L("Нет команды ", "Missing team ") + item.Team;
            ShowInk();
        }
        _syncing = false;
        SyncBounds();
    }

    private void SyncBounds()
    {
        _canvas.Selection = null;
        _canvas.GroupMembers = [];
        if (SelectedObject is { Locked: false } item && _properties.Visible)
        {
            if (!item.Hidden)
            {
                _canvas.GroupMembers = Members.Where(i => i != _selectedObject).Select(i =>
                {
                    var o = _draft.Objects[i];
                    return new Rect2I(o.X, o.Y, o.Width, o.Height);
                }).ToArray();
                _canvas.Selection = new Rect2I(item.X, item.Y, item.Width, item.Height);
            }
            _syncing = true;
            _bounds[0].MaxValue = MapWidth - item.Width;
            _bounds[1].MaxValue = MapHeight - item.Height;
            _bounds[2].MinValue = _bounds[3].MinValue = item.Minimum;
            _bounds[2].MaxValue = MapWidth - item.X;
            _bounds[3].MaxValue = MapHeight - item.Y;
            _bounds[0].Value = item.X;
            _bounds[1].Value = item.Y;
            _bounds[2].Value = item.Width;
            _bounds[3].Value = item.Height;
            _syncing = false;
        }
        _canvas.QueueRedraw();
    }

    private void AddObject(StadiumObjectKind kind, bool fabric = false)
    {
        if (kind == StadiumObjectKind.Animation) { OpenAnimation(false); return; }
        if (kind is StadiumObjectKind.Drum or StadiumObjectKind.Smoke or StadiumObjectKind.Confetti)
        {
            PlacePreset(BuiltIns().First(p => p.Item.Kind == kind));
            return;
        }
        string team = _teams.ElementAtOrDefault(Math.Max(1, _team.Selected)) ?? "";
        if (kind == StadiumObjectKind.Emblem && team == "") { Message(L("Нет команд", "No teams")); return; }
        var (w, h) = kind switch
        {
            StadiumObjectKind.Fans => (144, 70),
            StadiumObjectKind.Banner => Stands ? (256, 48) : (176, 36),
            StadiumObjectKind.Flag => (64, 64),
            _ => (56, 56)
        };
        int x = (MapWidth - w) / 2, y = 192 - h / 2;
        if (Stands)
        {
            x = kind == StadiumObjectKind.Banner ? 256 : 288 - w;
            y = kind == StadiumObjectKind.Banner ? 144 : 72 - h / 2;
        }
        if (kind == StadiumObjectKind.Fans)
        {
            if (!Stands) y = 0;
            Append(new StadiumObject(kind, Stands, x, y, w, Stands ? h : 28, 0x13, 0x31)
                { Crowd = StadiumCrowd.Default() });
            _fanPlay.ButtonPressed = true;
            return;
        }
        Append(new StadiumObject(kind, Stands, x, y, w, h, 0x13, 0x31,
            kind is StadiumObjectKind.Emblem or StadiumObjectKind.Flag ? team : "",
            kind == StadiumObjectKind.Banner ? L("ВПЕРЁД!", "GO TEAM!") : "")
            { Cloth = fabric || kind == StadiumObjectKind.Flag ? new StadiumCloth() : null });
        if (fabric || kind == StadiumObjectKind.Flag) _play.ButtonPressed = true;
    }

    private void Append(StadiumObject item)
    {
        if (_draft.Objects.Length >= StadiumFile.MaxObjects) return;
        Snapshot();
        _selectedObject = _draft.Objects.Length;
        _draft = _draft with { Objects = _draft.Objects.Append(item).ToArray() };
        RefreshObjects();
        Edit();
    }

    private void Replace(StadiumObject next, bool snapshot = true)
    {
        if (SelectedObject is not { Locked: false } old || old == next || !_properties.Visible) return;
        if (snapshot) Snapshot();
        if (old.Group != null && (old.X != next.X || old.Y != next.Y))
        {
            var ids = Members;
            var (dx, dy) = StadiumLayers.ClampMove(_draft.Objects, ids, next.X - old.X, next.Y - old.Y);
            foreach (int i in ids)
            {
                var other = _draft.Objects[i];
                _draft.Objects[i] = other with { X = other.X + dx, Y = other.Y + dy };
            }
            next = next with { X = old.X + dx, Y = old.Y + dy };
        }
        _draft.Objects[_selectedObject] = next;
        Edit();
    }

    private void ShowInk()
    {
        if (SelectedObject is { } item) _objectColour.Color = NesColour(_inkRole.Selected == 0 ? item.Primary : item.Secondary);
    }

    private void SetInk(byte ink)
    {
        if (!_canvas.ObjectMode) { Colour(ink); return; }
        if (SelectedObject is not { } item || item.Kind == StadiumObjectKind.Emblem || item.Picture != null || item.Animation != null || item.Locked || !_properties.Visible) return;
        if (item.Crowd is { Enabled: true } && _drawFan.ButtonPressed)
        {
            _fanInk = ink;
            _fanChip.Color = NesColour(ink);
            return;
        }
        Replace(_inkRole.Selected == 0 ? item with { Primary = ink } : item with { Secondary = ink });
        ShowInk();
    }

    private void BeginMove(Vector2I point, bool resize)
    {
        if (!resize)
            SelectItem(_indices.LastOrDefault(i =>
            {
                var part = _draft.Objects[i];
                return !part.Hidden && !part.Locked && new Rect2I(part.X, part.Y, part.Width, part.Height).HasPoint(point);
            }, -1));
        _dragStart = SelectedObject is { Hidden: false, Locked: false } movable ? movable : null;
        _dragPoint = point;
        _resizing = resize;
        _dragStarted = false;
    }

    private void MoveObject(Vector2I point)
    {
        if (_dragStart is not { } item) return;
        Vector2I delta = point - _dragPoint;
        var next = _resizing ? item with
        {
            Width = Math.Clamp(item.Width + delta.X, item.Minimum, MapWidth - item.X),
            Height = Math.Clamp(item.Height + delta.Y, item.Minimum, MapHeight - item.Y)
        } : item with
        {
            X = Math.Clamp(item.X + delta.X, 0, MapWidth - item.Width),
            Y = Math.Clamp(item.Y + delta.Y, 0, MapHeight - item.Height)
        };
        if (_resizing && _keepRatio.ButtonPressed && item.Picture is { } source)
        {
            int w = MapWidth - item.X, h = MapHeight - item.Y;
            if (Math.Abs(delta.X) >= Math.Abs(delta.Y)) w = next.Width;
            else h = next.Height;
            var size = FitSize(source.Width, source.Height, w, h);
            next = next with { Width = size.X, Height = size.Y };
        }
        if (next == SelectedObject) return;
        Replace(next, !_dragStarted);
        _dragStarted = true;
        SyncBounds();
    }
}
