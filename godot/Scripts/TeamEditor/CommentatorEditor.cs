using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

public partial class CommentatorEditor : MarginContainer
{
    private Strings _text = null!;
    private PixelFont _font = null!;
    private StadiumEditor _pixels = null!;
    private CommentatorFile _file = new();
    private readonly ItemList _events = List(), _lines = List();
    private readonly LineEdit _first = InputRow(), _second = InputRow();
    private readonly SpinBox _ticks = new() { MinValue = 1, MaxValue = CommentatorCue.MaxTicks };
    private readonly OptionButton _pose = new(), _rate = new();
    private readonly OptionButton _variantChoice = new() { FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly CheckBox _cycle = new();
    private Button _newVariant = null!, _cloneVariant = null!, _deleteVariant = null!,
        _earlier = null!, _later = null!;
    private readonly Label _status = new() { ClipText = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly Label _validation = Hint(), _original = Hint(), _art = Hint(), _timing = Hint(), _limits = Hint();
    private readonly TextureRect _screen = new() { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.Nearest,
        CustomMinimumSize = new Vector2(0, 155) };
    private readonly Button _play = new() { ToggleMode = true };
    private readonly CheckButton _wide = new();
    private Button _save = null!, _paste = null!, _reset = null!, _up = null!, _down = null!,
        _remove = null!, _insert = null!, _duplicate = null!, _restoreArt = null!;
    private CommentatorCue[]? _clipboard;
    private CommentatorCue[][] _variants = [];
    private CommentatorCue[] _sequence => _variants[_variant];
    private int _event, _index, _variant, _previewVariant;
    private bool _sync, _unreadable;
    private string Key => CommentaryEvents.All[_event].Key;
    private CommentatorCue Selected => _sequence[_index];
    private int Rate => _rate.GetSelectedId();
    private string L(string ru, string en) => _text.Language == "ru" ? ru : en;
    private string Title(int i) => L(CommentaryEvents.All[i].Ru, CommentaryEvents.All[i].En);
    private static ItemList List() => new() { SizeFlagsVertical = SizeFlags.ExpandFill, AllowReselect = true };
    private static LineEdit InputRow() => new() { MaxLength = 64 };
    private static Label Hint() => new() { Modulate = EditorTheme.Muted, AutowrapMode = TextServer.AutowrapMode.WordSmart };

    private static Button Tool(Node panel, string title, Action run)
    {
        var b = new Button { Text = title };
        b.Pressed += run;
        panel.AddChild(b);
        return b;
    }

    private static HBoxContainer Row(Node panel, params Control[] children)
    {
        var row = new HBoxContainer();
        panel.AddChild(row);
        foreach (var child in children) row.AddChild(child);
        return row;
    }

    private static VBoxContainer Column(Node parent, string title, int width)
    {
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(width, 420), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 7);
        parent.AddChild(box);
        var heading = new Label { Text = title, Modulate = EditorTheme.Accent };
        heading.AddThemeFontSizeOverride("font_size", 20);
        box.AddChild(heading);
        return box;
    }

    internal void Build(Strings text, StadiumEditor pixels)
    {
        _text = text;
        _pixels = pixels;
        _font = ClientText.Font();
        foreach (var side in new[] { "left", "top", "right", "bottom" }) AddThemeConstantOverride("margin_" + side, 14);
        var panel = new VBoxContainer();
        AddChild(panel);
        var top = Row(panel, _status);
        _save = Tool(top, L("Сохранить для игры", "Save for game"), Save);
        _save.AddThemeColorOverride("font_color", Colors.LightGreen);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        panel.AddChild(scroll);
        var body = Row(scroll);
        body.SizeFlagsHorizontal = body.SizeFlagsVertical = SizeFlags.ExpandFill;
        body.AddThemeConstantOverride("separation", 14);

        var left = Column(body, L("Ситуации", "Situations"), 255);
        left.AddChild(_events);
        for (int i = 0; i < CommentaryEvents.All.Length; i++) _events.AddItem(Title(i));
        _events.ItemSelected += i => SelectEvent((int)i);
        left.AddChild(new Label { Text = L("Варианты по кругу • до 8", "Round robin • up to 8 variants"), Modulate = EditorTheme.Accent });
        var picker = Row(left, _variantChoice);
        _variantChoice.ItemSelected += i => SelectVariant((int)i);
        _earlier = Tool(picker, "←", () => MoveVariant(-1));
        _earlier.TooltipText = L("Поставить раньше", "Move variant earlier");
        _later = Tool(picker, "→", () => MoveVariant(1));
        _later.TooltipText = L("Поставить позже", "Move variant later");
        var variants = Row(left);
        _newVariant = Tool(variants, L("+ Вариант", "+ Variant"), () => AddVariant(false));
        _cloneVariant = Tool(variants, L("Копия", "Clone"), () => AddVariant(true));
        _deleteVariant = Tool(variants, "−", DeleteVariant);
        _deleteVariant.TooltipText = L("Удалить выбранный вариант", "Delete selected variant");
        var clipboard = Row(left);
        Tool(clipboard, L("Копировать", "Copy sequence"), () =>
        {
            _clipboard = _sequence.ToArray();
            _paste.Disabled = false;
            _status.Text = L("Скопирована цепочка • ", "Sequence copied • ") + Title(_event);
        });
        _paste = Tool(clipboard, L("Вставить", "Paste"), () => Replace(_clipboard!.ToArray(), 0));
        _paste.Disabled = true;
        _paste.TooltipText = L("Заменить выбранный вариант", "Replace selected variant");
        _reset = Tool(left, L("Вернуть штатную реакцию", "Restore default reaction"), () =>
        {
            _file.SetVariants(Key, []);
            SelectEvent(_event);
            Dirty();
        });
        _reset.TooltipText = L("Сбросить все варианты этой ситуации", "Reset all variants for this situation");

        body.AddChild(new VSeparator());
        var middle = Column(body, L("Порядок реплик", "Sequence"), 284);
        middle.AddChild(_lines);
        _lines.CustomMinimumSize = new Vector2(0, 94);
        _lines.ItemSelected += i => SelectCue((int)i);
        var actions = Row(middle);
        _insert = Tool(actions, L("+ Реплика", "+ Cue"), () => Insert(false));
        _duplicate = Tool(actions, L("Копия", "Clone"), () => Insert(true));
        _up = Tool(actions, "↑", () => Move(-1));
        _down = Tool(actions, "↓", () => Move(1));
        _remove = Tool(actions, "−", () => Replace(_sequence.Where((_, i) => i != _index).ToArray(),
            Math.Min(_index, _sequence.Length - 2)));
        _remove.TooltipText = L("Удалить реплику", "Remove cue");
        middle.AddChild(_limits);
        middle.AddChild(_screen);
        _play.Text = L("С начала", "Replay");
        _play.TooltipText = L("Показать всю цепочку по кругу", "Loop the full sequence");
        _play.Toggled += on =>
        {
            _play.Text = on ? L("Стоп", "Stop") : L("С начала", "Replay");
            if (on) { _elapsed = 0; PlayStep(0); }
            else ShowSelected();
        };
        _wide.Text = "16:9";
        _wide.TooltipText = L("Выключите для просмотра в 4:3", "Turn off for a 4:3 preview");
        _wide.Toggled += _ => Render(_step);
        foreach (int rate in new[] { 20, 30, 60 }) _rate.AddItem($"{rate} Hz", rate);
        _rate.Selected = 0;
        _rate.ItemSelected += _ => { _play.ButtonPressed = false; ShowSelected(); };
        Row(middle, _play, _rate, _wide);
        _cycle.Text = L("Все варианты по кругу", "Cycle all variants");
        _cycle.Toggled += _ => { if (_play.ButtonPressed) { _elapsed = 0; PlayStep(0); } };
        middle.AddChild(_cycle);
        middle.AddChild(_timing);

        body.AddChild(new VSeparator());
        var right = Column(body, L("Реплика и портрет", "Caption and portrait"), 300);
        right.AddChild(_original);
        _first.PlaceholderText = L("Строка 1", "Line 1");
        _second.PlaceholderText = L("Строка 2", "Line 2");
        right.AddChild(_first);
        right.AddChild(_second);
        right.AddChild(_validation);
        _first.TextChanged += _ => EditText();
        _second.TextChanged += _ => EditText();
        Row(right, new Label { Text = L("Шагов (1–600)", "Steps (1–600)") }, _ticks);
        _ticks.ValueChanged += n => { if (!_sync) UpdateCue(Selected with { Ticks = (int)n }); };
        right.AddChild(new HSeparator());
        right.AddChild(_art);
        foreach (string pose in L("Наблюдает|Говорит|Радость|Удивление|Волнение|Восторг|Злость|Улыбка|Моргает|Кусает губу|Крик|Облегчение|Шок|Чистый холст",
            "Watching|Speaking|Delighted|Surprised|Nervous|Dazzled|Furious|Grinning|Blinking|Biting lip|Screaming|Relieved|Stunned|Blank").Split('|'))
            _pose.AddItem(pose);
        right.AddChild(_pose);
        Tool(right, L("Рисовать и анимировать…", "Draw and animate…"), Paint);
        _restoreArt = Tool(right, L("Вернуть штатный портрет", "Restore default portrait"),
            () => UpdateCue(Selected with { Portrait = null }));
        var help = Hint();
        help.Text = L("Обе строки пусты — текст из игры. При повторе ситуации появится следующий вариант. Стрелки ← → меняют порядок вариантов, ↑ ↓ — порядок реплик.",
            "Leave both rows empty for game text. Each repeat uses the next variant. Use ← → to order variants and ↑ ↓ to order cues.");
        right.AddChild(help);
        try { _file = CommentatorFile.Load(TeamEditorView.ModsDir, _font, CommentaryEvents.Keys); }
        catch (Exception e) when (StadiumLibrary.FileError(e))
        {
            _unreadable = true;
            _status.Text = L("Проверьте mods/commentator.json • ", "Check mods/commentator.json • ") + e.Message;
            _status.TooltipText = _status.Text;
        }
        for (int i = 0; i < _events.ItemCount; i++) Mark(i);
        SelectEvent(0);
        if (!_unreadable) _status.Text = L("Выберите ситуацию. Свои реакции отмечены ●", "Choose a situation. Custom reactions show ●");
    }

    private void Mark(int i)
    {
        string key = CommentaryEvents.All[i].Key;
        bool own = _file.Reactions.ContainsKey(key);
        int count = 1 + (_file.Alternatives.GetValueOrDefault(key)?.Length ?? 0);
        _events.SetItemText(i, (own ? count > 1 ? $"● {count}  " : "● " : "") + Title(i));
        _events.SetItemCustomFgColor(i, own ? Colors.LightGreen : EditorTheme.Text);
    }

    private void SelectEvent(int i)
    {
        _event = i;
        _events.Select(i);
        _variants = _file.Variants(Key);
        if (_variants.Length == 0) _variants = [BlankVariant()];
        Mark(i);
        SelectVariant(0);
    }

    private CommentatorCue[] BlankVariant() => [new("", "", DefaultDuration(Key))];

    private void SelectVariant(int index)
    {
        _variant = index;
        SelectCue(0);
    }

    private void AddVariant(bool clone)
    {
        if (_variants.Length >= CommentatorFile.MaxVariants) return;
        _variants = [.. _variants, clone ? _sequence.ToArray() : BlankVariant()];
        CommitVariants(_variants.Length - 1);
    }

    private void MoveVariant(int delta)
    {
        int other = _variant + delta;
        if ((uint)other >= _variants.Length) return;
        (_variants[other], _variants[_variant]) = (_variants[_variant], _variants[other]);
        CommitVariants(other);
    }

    private void DeleteVariant()
    {
        if (_variants.Length == 1) return;
        _variants = _variants.Where((_, i) => i != _variant).ToArray();
        CommitVariants(Math.Min(_variant, _variants.Length - 1));
    }

    private void CommitVariants(int selected)
    {
        _file.SetVariants(Key, _variants);
        SelectVariant(selected);
        Dirty();
    }

    private static int DefaultDuration(string key) => key switch
    {
        "hud.possession" or "hud.dribble" or "keeper_ball" or "hud.live" => 60,
        "hud.pass" or "hud.hurry" or "hud.thirty" or "hud.ten" or "hud.spot" or "shootout_kick" or "hud.free" => 24,
        "hud.tea" or "hud.enough" or "hud.encore" or "hud.breathe" or "hud.shootout" => 64,
        _ => 38
    };

    private void SelectCue(int index)
    {
        _index = index;
        _sync = true;
        _first.Text = Selected.First;
        _second.Text = Selected.Second;
        _ticks.Value = Selected.Ticks;
        _sync = false;
        Refresh();
    }

    private void Replace(CommentatorCue[] cues, int index)
    {
        _variants[_variant] = cues;
        _file.SetVariants(Key, _variants);
        SelectCue(index);
        Dirty();
    }

    private void Insert(bool copy)
    {
        var cues = _sequence.ToList();
        cues.Insert(_index + 1, copy ? Selected : new("", "", Selected.Ticks));
        Replace(cues.ToArray(), _index + 1);
    }

    private void Move(int offset)
    {
        var other = _index + offset;
        (_sequence[other], _sequence[_index]) = (Selected, _sequence[other]);
        Replace(_sequence, other);
    }

    private void EditText()
    {
        if (!_sync) UpdateCue(Selected with { First = _first.Text, Second = _second.Text });
    }

    private void UpdateCue(CommentatorCue cue)
    {
        _sequence[_index] = cue;
        _file.SetVariants(Key, _variants);
        Refresh();
        Dirty();
    }

    private void Dirty()
    {
        Mark(_event);
        if (!_unreadable) _status.Text = L("Есть несохранённые изменения", "Unsaved changes");
    }

    private void Paint()
    {
        var clip = Selected.Portrait;
        if (clip == null)
        {
            var pixels = _preview.CommentatorPortrait(_pose.Selected);
            clip = new StadiumAnimation(CommentatorCue.Width, CommentatorCue.Height, [new StadiumCel(6, pixels)]);
        }
        _pixels.EditPortrait(clip, Rate, result => UpdateCue(Selected with { Portrait = result }));
    }

    private void Refresh()
    {
        _play.SetPressedNoSignal(false);
        _play.Text = L("С начала", "Replay");
        _variantChoice.Clear();
        for (int i = 0; i < _variants.Length; i++)
        {
            string title = _variants[i][0].First;
            if (title.Length == 0) title = L("Из игры", "Game text");
            _variantChoice.AddItem($"{i + 1}/{_variants.Length}  ·  {title}");
        }
        _variantChoice.Selected = _variant;
        _newVariant.Disabled = _cloneVariant.Disabled = _variants.Length >= CommentatorFile.MaxVariants;
        _deleteVariant.Disabled = _variants.Length == 1;
        _earlier.Disabled = _variant == 0;
        _later.Disabled = _variant == _variants.Length - 1;
        _cycle.Visible = _variants.Length > 1;
        _cycle.Disabled = _variants.Any(sequence => sequence.Any(c => !c.ValidText(_font)));
        _lines.Clear();
        foreach (var cue in _sequence)
        {
            string caption = cue.First.Length == 0 ? L("Из игры", "Game text") : (cue.First + " " + cue.Second).Trim();
            int i = _lines.ItemCount;
            _lines.AddItem($"{i + 1}   {cue.Ticks}   {caption}");
            if (!cue.ValidText(_font)) _lines.SetItemCustomFgColor(i, Colors.Salmon);
        }
        _lines.Select(_index);
        _lines.EnsureCurrentIsVisible();
        _insert.Disabled = _duplicate.Disabled = _sequence.Length >= CommentatorFile.MaxCues;
        _up.Disabled = _index == 0;
        _down.Disabled = _index == _sequence.Length - 1;
        _remove.Disabled = _sequence.Length == 1;
        _reset.Disabled = !_file.Reactions.ContainsKey(Key);
        _restoreArt.Disabled = Selected.Portrait == null;
        _pose.Disabled = Selected.Portrait != null;
        _art.Text = "20 × 22  •  " + (Selected.Portrait == null ? L("Шаблон для рисования", "Drawing template") :
            L($"Кадров {Selected.Portrait.Frames.Length} / 32", $"Frames {Selected.Portrait.Frames.Length} / 32"));
        _limits.Text = L($"Реплик {_sequence.Length} / 12", $"Cues {_sequence.Length} / 12") + "   •   " +
            L("по порядку сверху вниз", "top to bottom");
        string count = $"{Selected.First.Length}/8  +  {Selected.Second.Length}/8";
        bool valid = Selected.ValidText(_font);
        _validation.Modulate = valid ? EditorTheme.Muted : Colors.Salmon;
        _validation.Text = count + "   " + (valid ? L("2 строки по 8 знаков", "2 rows of 8 characters") :
            Selected.First.Length > CommentatorCue.Cells || Selected.Second.Length > CommentatorCue.Cells
                ? L("В строке больше 8 знаков", "Row exceeds 8 characters") :
            string.IsNullOrWhiteSpace(Selected.First) || (Selected.Second.Length > 0 && string.IsNullOrWhiteSpace(Selected.Second))
                ? L("Заполните строку или удалите пробелы", "Fill the row or remove extra spaces") :
            L("Знака нет в шрифте игры", "Missing game font character"));
        _save.Disabled = _unreadable;
        _play.Disabled = _sequence.Any(c => !c.ValidText(_font));
        PreparePreview(_variant);
        ShowSelected();
    }

    private void PreparePreview(int variant)
    {
        _previewVariant = variant;
        _preview = new Hud(c => _font.Glyph(c).ToArray(), new HudLabels(), KunioSession.SpriteImage, _text.Get);
        var track = _reset.Disabled || _play.Disabled ? null : ClientText.Track(_variants[variant]);
        string original = _preview.SampleCommentary(Key, track);
        _original.Text = L("В игре • ", "Default • ") + _text[original];
    }

    private void Save()
    {
        foreach (string key in _file.Reactions.Keys)
        {
            var variants = _file.Variants(key);
            int variant = Array.FindIndex(variants, cues => cues.Any(c => !c.ValidText(_font)));
            if (variant < 0) continue;
            int bad = Array.FindIndex(variants[variant], c => !c.ValidText(_font));
            SelectEvent(Array.FindIndex(CommentaryEvents.All, e => e.Key == key));
            SelectVariant(variant);
            SelectCue(bad);
            _status.Text = L("Исправьте текст реплики ", "Correct the text in cue ") + (bad + 1);
            return;
        }
        try
        {
            _file.Save(TeamEditorView.ModsDir, _font, CommentaryEvents.Keys);
            _status.Text = L("Сохранено • Главная → Тестировать в игре", "Saved • Home → Test in game");
        }
        catch (Exception e) when (StadiumLibrary.FileError(e)) { _status.Text = e.Message; }
    }

    private Hud _preview = null!;

    // Called with the team editor smoke's isolated mods folder.
    internal void Smoke(Action draw)
    {
        for (int i = 0; i < CommentaryEvents.All.Length; i++)
        {
            SelectEvent(i);
            UpdateCue(new("A", "B", 15));
            _wide.ButtonPressed = !_wide.ButtonPressed;
            Render(12);
            if (_play.Disabled || _texture == null) throw new InvalidOperationException(Key);
        }
        SelectEvent(Array.FindIndex(CommentaryEvents.All, e => e.Key == "hud.goal"));
        _pose.Selected = _pose.ItemCount - 1;
        Paint();
        draw();
        Insert(false);
        UpdateCue(new("B", "", 4));
        Move(-1);
        AddVariant(true);
        UpdateCue(new("C", "", 7));
        if (_variants[0][0].First != "B") throw new InvalidOperationException("Shared variant edit");
        MoveVariant(-1);
        AddVariant(false);
        DeleteVariant();
        MoveVariant(-1);
        _cycle.ButtonPressed = true;
        PlayStep(19);
        if (_previewVariant != 1 || _step != 0) throw new InvalidOperationException("Variant preview");
        PlayStep(41);
        if (_previewVariant != 0 || _step != 0) throw new InvalidOperationException("Variant wrap");
        ShowSelected();
        Save();
        var file = CommentatorFile.Load(TeamEditorView.ModsDir, _font, CommentaryEvents.Keys);
        var cues = file.Reactions[Key];
        if (file.Reactions.Count != CommentaryEvents.All.Length || cues[0].First != "B" || file.Variants(Key)[1][0].First != "C" ||
            cues[1].Portrait?.Frames[1].Ticks != 3) throw new InvalidOperationException("Commentator sequence");
        var hud = new Hud(c => _font.Glyph(c).ToArray(), new HudLabels());
        ClientText.LoadCommentator(hud, TeamEditorView.ModsDir, _font);
        hud.Advance(_ram, [new MatchFact(MatchAction.Goal, 0)]);
        for (int t = 0; t < 41; t++)
        {
            hud.Render(_ram, _state, _canvas, Hud.Width, 0);
            byte pixel = _canvas[(Hud.Height - 5) * Hud.Width + Hud.Width - 9];
            int age = t < 19 ? t - 4 : t - 26;
            if (age >= 0 && pixel != (age % 9 < 6 ? 18 : 19)) throw new InvalidOperationException($"Portrait {t} = {pixel}");
            hud.Advance(_ram, t == 18 ? [new MatchFact(MatchAction.Goal, 0)] : []);
        }
        GD.Print($"KUNIO SMOKE COMMENTATOR {file.Reactions.Count} events, variant order, preview, painted frames and HUD rotation OK");
    }
    private readonly byte[] _ram = new byte[ClassicMatch.StateSize], _canvas = new byte[Hud.Width * Hud.CompactHeight];
    private readonly ClassicStepState _state = new();
    private double _elapsed;
    private int _step;
    private byte[] _rgb = [];
    private ImageTexture? _texture;
    private void ShowSelected()
    {
        if (_previewVariant != _variant) PreparePreview(_variant);
        Render(_sequence.Take(_index).Sum(c => c.Ticks));
    }

    public override void _Process(double delta)
    {
        if (!_play.ButtonPressed || !IsVisibleInTree()) return;
        _elapsed += delta;
        PlayStep((int)(_elapsed * Rate));
    }

    private void PlayStep(int step)
    {
        int variant = _variant;
        if (_cycle.ButtonPressed && !_cycle.Disabled && _variants.Length > 1)
        {
            step %= _variants.Sum(cues => cues.Sum(c => c.Ticks));
            variant = 0;
            foreach (var sequence in _variants)
            {
                int duration = sequence.Sum(c => c.Ticks);
                if (step < duration) break;
                step -= duration;
                variant++;
            }
        }
        else step %= _sequence.Sum(c => c.Ticks);
        if (_previewVariant == variant && _step == step) return;
        if (_previewVariant != variant) PreparePreview(variant);
        Render(step);
    }

    private void Render(int step)
    {
        _step = step;
        var cues = _variants[_previewVariant];
        int total = cues.Sum(c => c.Ticks);
        int index = 0, offset = step;
        while (index + 1 < cues.Length && offset >= cues[index].Ticks)
        {
            offset -= cues[index].Ticks;
            index++;
        }
        string prefix = _variants.Length > 1 ? $"№{_previewVariant + 1}  •  " : "";
        _timing.Text = prefix + L($"Реплика {index + 1}", $"Cue {index + 1}") + $"   •   {step + 1}/{total}   •   {total / (double)Rate:0.##} " + L("с", "s");
        if (KunioSession.Palette is not { } palette) return;
        _preview.SeekCommentary(step);
        int w = _wide.ButtonPressed ? Hud.Width : ModernView.ClassicWidth;
        int h = Hud.HeightFor(w), left = (w + Hud.MapWidth) / 2 + 2, width = w - left;
        _preview.Render(_ram, _state, _canvas, w, 0);
        bool resize = _rgb.Length != width * h * 3;
        if (resize) _rgb = new byte[width * h * 3];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < width; x++)
            Array.Copy(palette, 3 * _canvas[y * w + left + x], _rgb, 3 * (y * width + x), 3);
        using var img = Image.CreateFromData(width, h, false, Image.Format.Rgb8, _rgb);
        if (resize) _screen.Texture = _texture = ImageTexture.CreateFromImage(img);
        else _texture!.Update(img);
    }
}
