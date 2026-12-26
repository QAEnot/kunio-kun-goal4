using System;
using System.Collections.Generic;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Client;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E22.l: the network game's first screen in the UI kit (E5.m made it with Godot controls).
/// Up/Down move the cursor; A on a field starts typing into it (<see cref="Editing"/>: the view feeds the keyboard with
/// <see cref="Type"/> and <see cref="Erase"/>, Enter or Esc ends it, <see cref="EndEdit"/>); A on an action raises <see cref="Chosen"/>;
/// B is Назад.
/// <para>E30.d: the row Роль under the fields switches Играть / Смотреть (<see cref="Watch"/>, A or Left/Right): the Hello role wish
/// (docs/UPDATES.md §5).</para>
/// <para>E31.a (developer 2026-12-17): under the header the line «Конфигурация №N» or «Новая конфигурация» with ◀ ▶: Left/Right (off
/// the Роль and Связь rows, outside editing) show the next or previous saved config of <see cref="Configs"/> in a loop through the new one
/// (empty fields); unsaved edits are dropped (the message says so). Fields Имя конфига, Адрес, Порт, Ключ, Имя игрока, the row Роль,
/// then Сохранить конфигурацию, Удалить конфигурацию (asks first, <see cref="Ask"/>), Создать игру, Подключиться к игре,
/// Переподключиться (when a dropped room can be rejoined), Назад, Дебаг-режим.</para>
/// <para>E31.b: <see cref="Paste"/> puts a checked clipboard text into a field (the view reads the clipboard: Ctrl+V on the field
/// under the cursor, and the offer «Enter — вставить из буфера / Esc — ввести вручную» in <see cref="Prompt"/> when typing starts).</para>
/// </summary>
public sealed class JoinMenuScreen : UiScreen
{
    public enum Row { ConfigName, Address, Port, Key, Name, Password, Transport, Role, Invite, Save, Delete, Host, Join, Reconnect, Back, Debug }

    public const int Fields = 6, ValueChars = 15;
    private const int ConfigY = 26, Top = 40, RowStep = 10, ActionsGap = 4, ValueX = 120, MessageY = 194, MessageStep = 10;
    private static readonly string[] Labels = { "net.config_name", "net.address", "net.port", "net.key", "net.player_name", "net.med.password" };
    private static readonly int[] Limits = FieldPaste.Limits;
    private readonly string[] _values = new string[Fields];

    public JoinMenuScreen(Strings text, NetConfigs configs, string? reconnect) : base(text)
    {
        Configs = configs;
        ReconnectText = reconnect;
        Load();
        Init();
    }

    /// <summary>E31.a: the saved configs; the screen shows <see cref="NetConfigs.Current"/>.</summary>
    public NetConfigs Configs { get; }

    /// <summary>The label of Переподключиться (with the room's address), null: the row is not shown.</summary>
    public string? ReconnectText { get; }

    public int Cursor { get; private set; }

    /// <summary>E30.d: Смотреть chosen (join as a spectator), else Играть.</summary>
    public bool Watch { get; set; }
    public bool Mednafen { get; private set; }
    public bool CopyInvite { get; private set; }

    /// <summary>The field being typed into, -1 for none.</summary>
    public int Editing { get; private set; } = -1;

    /// <summary>Frames since the screen opened (the typing cursor blinks).</summary>
    public long Frame { get; set; }

    /// <summary>The message under the menu (why something failed), null for none.</summary>
    public string? Message { get; set; }

    /// <summary>E31.a: a question in a box over the menu (two lines); A or Start answer yes, B no. Null: none.</summary>
    public (string First, string Second)? Prompt { get; private set; }

    private Action? _yes, _no;

    public string Value(Row field) => _values[(int)field];

    /// <summary>The values on the screen as a config (to save or to remember).</summary>
    public NetConfig Shown => new()
    {
        Name = _values[(int)Row.ConfigName], Address = _values[(int)Row.Address], Port = _values[(int)Row.Port], Key = _values[(int)Row.Key],
        PlayerName = _values[(int)Row.Name], Watch = Watch, Mednafen = Mednafen,
    };

    /// <summary>The screen differs from the stored values of the current config.</summary>
    public bool Edited => !Shown.SameAs(Configs.Values);

    /// <summary>Save, Delete, Host, Join, Reconnect, Back or Debug chosen.</summary>
    public event Action<Row>? Chosen;

    /// <summary>A field starts (true) or stops (false) taking the keyboard.</summary>
    public event Action<bool>? EditChanged;

    /// <summary>E31.a: another config is shown (Left/Right).</summary>
    public event Action? Switched;

    private List<Row> Rows()
    {
        var rows = new List<Row> { Row.ConfigName, Row.Transport, Row.Address, Row.Port };
        if (Mednafen) rows.Add(Row.Password);
        rows.AddRange(new[] { Row.Key, Row.Name, Row.Role, Row.Invite, Row.Save, Row.Delete });
        if (!Mednafen) rows.Add(Row.Host);
        rows.Add(Row.Join);
        if (ReconnectText != null) rows.Add(Row.Reconnect);
        rows.Add(Row.Back);
        rows.Add(Row.Debug);
        return rows;
    }

    public Row Current => Rows()[Cursor];

    /// <summary>Shows the stored values of the current config.</summary>
    public void Load(bool keepPassword = false)
    {
        Row selected = Current;
        NetConfig c = Configs.Values;
        _values[(int)Row.ConfigName] = c.Name;
        _values[(int)Row.Address] = c.Address;
        _values[(int)Row.Port] = c.Port;
        _values[(int)Row.Key] = c.Key;
        _values[(int)Row.Name] = c.PlayerName;
        if (!keepPassword) _values[(int)Row.Password] = "";
        Mednafen = c.Mednafen;
        Watch = c.Watch;
        if (selected == Row.Password && !Mednafen) selected = Row.Key;
        if (selected == Row.Host && Mednafen) selected = Row.Join;
        Cursor = Rows().IndexOf(selected);
    }

    /// <summary>Opens <see cref="Prompt"/>; <paramref name="yes"/> or <paramref name="no"/> runs when it is answered.</summary>
    public void Ask(string first, string second, Action yes, Action? no = null)
    {
        Prompt = (first, second);
        _yes = yes;
        _no = no;
    }

    /// <summary>Answers <see cref="Prompt"/> (the view's Enter/Esc keys come here too).</summary>
    public void Answer(bool yes)
    {
        if (Prompt == null) return;
        Action? run = yes ? _yes : _no;
        Prompt = null;
        _yes = _no = null;
        run?.Invoke();
    }

    protected override void Build()
    {
        Elements.Add(new UiHeader(Text["net.menu_title"]) { Y = 12, X = 64 });
        Elements.Add(new Menu(this));
    }

    internal event Action<bool>? FinishField;

    internal override void Command(byte button)
    {
        if (Editing < 0) { base.Command(button); return; }
        if (button is not (PadBits.A or PadBits.Start or PadBits.B)) return;
        if (Prompt != null) Answer(button != PadBits.B);
        else if (FinishField != null) FinishField(button != PadBits.B);
        else EndEdit();
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if (Editing >= 0) return true;
        if (Prompt != null)
        {
            if ((pressed & (PadBits.A | PadBits.Start)) != 0) Answer(yes: true);
            else if ((pressed & PadBits.B) != 0) Answer(yes: false);
            return true;
        }
        int count = Rows().Count;
        if ((pressed & PadBits.Up) != 0) Cursor = (Cursor + count - 1) % count;
        if ((pressed & PadBits.Down) != 0) Cursor = (Cursor + 1) % count;
        if (Current == Row.Transport && (pressed & (PadBits.A | PadBits.Start | PadBits.Left | PadBits.Right)) != 0)
        {
            Mednafen = !Mednafen;
            ref string port = ref _values[(int)Row.Port];
            if (port.Length == 0 || port == (Mednafen ? "7777" : "4046")) port = Mednafen ? "4046" : "7777";
            _values[(int)Row.Password] = "";
            Message = null;
        }
        else if (Current == Row.Role && (pressed & (PadBits.A | PadBits.Start | PadBits.Left | PadBits.Right)) != 0)
        {
            Watch = !Watch;
            Message = null;
        }
        else if (Current == Row.Invite && (pressed & (PadBits.Left | PadBits.Right)) != 0)
        {
            CopyInvite = !CopyInvite;
            Message = null;
        }
        else if ((pressed & (PadBits.Left | PadBits.Right)) != 0) Switch((pressed & PadBits.Right) != 0);
        else if ((pressed & (PadBits.A | PadBits.Start)) != 0)
        {
            Row row = Current;
            if ((int)row < Fields)
            {
                Editing = (int)row;
                Message = null;
                EditChanged?.Invoke(true);
            }
            else Chosen?.Invoke(row);
        }
        else if ((pressed & PadBits.B) != 0) Chosen?.Invoke(Row.Back);
        return true;
    }

    /// <summary>E31.a: the next (or previous) config, the new one between the last and the first.</summary>
    public void Switch(bool next)
    {
        bool dropped = Edited;
        if (next) Configs.Next();
        else Configs.Previous();
        Load();
        Message = dropped ? Text["net.config_dropped"] : null;
        Switched?.Invoke();
    }

    /// <summary>A typed character goes into the field being edited (the port takes digits only; each field has a length limit).</summary>
    public void Type(char c)
    {
        if (Editing < 0 || char.IsControl(c)) return;
        Message = null;
        if (Editing == (int)Row.Port && !char.IsDigit(c)) return;
        string v = _values[Editing];
        if (v.Length >= Limits[Editing]) return;
        if (Editing == (int)Row.Name && System.Text.Encoding.UTF8.GetByteCount(v + c) > 32) return;
        _values[Editing] = v + c;
    }

    public void Erase()
    {
        if (Editing < 0 || _values[Editing].Length == 0) return;
        _values[Editing] = _values[Editing].Substring(0, _values[Editing].Length - 1);
    }

    /// <summary>E31.b: the field under the cursor (typed into or not), -1 when the cursor is on another row.</summary>
    public int FieldAtCursor => Editing >= 0 ? Editing : (int)Current < Fields ? (int)Current : -1;

    /// <summary>E31.b: puts a checked clipboard text (<see cref="FieldPaste.Clean"/>) into <paramref name="field"/>, replacing its value;
    /// an address's <c>:port</c> goes into Порт.</summary>
    public void Paste(int field, PastedText text)
    {
        _values[field] = text.Value;
        if (field == (int)Row.Address && text.Port != null) _values[(int)Row.Port] = text.Port;
        Message = null;
    }

    /// <summary>E30.i: replaces the address, the port and the key (a restart's <c>--join</c>: the key is asked again).</summary>
    public void Fill(string address, string port, string key)
    {
        Mednafen = false;
        _values[(int)Row.Password] = "";
        _values[(int)Row.Address] = address.Length > Limits[(int)Row.Address] ? address[..Limits[(int)Row.Address]] : address;
        _values[(int)Row.Port] = port;
        _values[(int)Row.Key] = key;
    }

    // Invites always use an unsaved form. A relay password belongs only to its
    // original endpoint and must never be sent to a different one.
    public void Accept(RoomInvite invite)
    {
        string password = Mednafen && invite.Mednafen && invite.Address == Value(Row.Address) &&
            invite.Port == Value(Row.Port) ? Value(Row.Password) : "";
        while (!Configs.IsNew) Configs.Next();
        _values[(int)Row.ConfigName] = "";
        Fill(invite.Address, invite.Port, invite.Key);
        Mednafen = invite.Mednafen;
        _values[(int)Row.Password] = password;
        Cursor = Rows().IndexOf(Row.Join);
        Message = null;
    }

    /// <summary>E30.i: the cursor on <paramref name="field"/> and typing into it (the room key after a restart).</summary>
    public void Edit(Row field)
    {
        IReadOnlyList<Row> rows = Rows();
        int at = -1;
        for (int i = 0; i < rows.Count; i++) if (rows[i] == field) at = i;
        if (at < 0 || (int)field >= Fields) return;
        Cursor = at;
        Editing = (int)field;
        EditChanged?.Invoke(true);
    }

    public void EndEdit()
    {
        if (Editing < 0) return;
        Editing = -1;
        EditChanged?.Invoke(false);
    }

    /// <summary>Words of <paramref name="text"/> in lines of at most <paramref name="chars"/> characters (8 pixels each).</summary>
    public static List<string> Wrap(string text, int chars)
    {
        var lines = new List<string>();
        string line = "";
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string w = word.Length > chars ? word.Substring(0, chars) : word;
            if (line.Length == 0) line = w;
            else if (line.Length + 1 + w.Length <= chars) line += " " + w;
            else { lines.Add(line); line = w; }
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }

    private sealed class Menu : UiElement
    {
        private readonly JoinMenuScreen _s;
        public Menu(JoinMenuScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            string config = _s.Configs.IsNew ? _s.Text["net.config_new"] : _s.Text.Format("net.config_no", _s.Configs.Current + 1);
            canvas.Centred(ConfigY, "◀ " + config + " ▶", UiColors.Other);

            if (_s.Prompt == null && _s.Editing < 0)
                _s.Hit(8, ConfigY - 2, 240, 12, (click, at) => { if (click) _s.Switch(at >= 128); });
            IReadOnlyList<Row> rows = _s.Rows();
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                int y = Top + RowStep * i + (row > Row.Role ? ActionsGap : 0);       // E30.d: Роль sits with the fields
                int index = i;
                if (_s.Prompt == null)
                    _s.Hit(14, y - 1, 232, RowStep, (click, at) =>
                    {
                        if (_s.Editing >= 0)
                        {
                            if (!click) return;
                            _s.EndEdit();
                            if (_s.Cursor == index) return;
                        }
                        _s.Cursor = index;
                        if (click) _s.Command(row == Row.Invite && at >= ValueX ? PadBits.Right : PadBits.A);
                    });
                if (row == Row.Transport)
                {
                    canvas.Text(24, y, _s.Text["net.transport"], UiColors.Other);
                    canvas.Text(ValueX, y, "◀ " + (_s.Mednafen ? "Mednafen" : _s.Text["net.direct"]) + " ▶", UiColors.Text);
                }
                else if (row == Row.Role)
                {
                    canvas.Text(24, y, _s.Text["net.role"], UiColors.Other);
                    canvas.Text(ValueX, y, "◀ " + _s.Text[_s.Watch ? "net.role.watch" : "net.role.play"] + " ▶", UiColors.Text);
                }
                else if (row == Row.Invite)
                {
                    canvas.Text(24, y, _s.Text["net.invite"], UiColors.Other);
                    canvas.Text(ValueX, y, "◀ " + _s.Text[_s.CopyInvite ? "net.invite.copy" : "net.invite.paste"] + " ▶", UiColors.Text);
                }
                else if ((int)row < Fields)
                {
                    string label = _s.Mednafen && row == Row.Port ? "net.med.port" : Labels[(int)row];
                    canvas.Text(24, y, Short(_s.Text[label], 12), UiColors.Other);
                    string value = _s._values[(int)row];                                   // E22.r: the key is shown (developer, 2026-12-15)
                    if (row == Row.Password) value = new string('*', value.Length);
                    bool editing = _s.Editing == (int)row;
                    if (editing && _s.Frame / 16 % 2 == 0) value += "_";
                    if (value.Length > ValueChars) value = value.Substring(value.Length - ValueChars);
                    if (row == Row.Password && value.Length == 0 && !editing) canvas.Text(ValueX, y, _s.Text["net.med.none"], UiColors.Dim);
                    else canvas.Text(ValueX, y, value, editing ? UiColors.Used : UiColors.Text);
                }
                else
                {
                    string label = row switch
                    {
                        Row.Save => _s.Text["net.save_config"],
                        Row.Delete => _s.Text["net.delete_config"],
                        Row.Host => _s.Text["net.host_game"],
                        Row.Join when _s.Mednafen => _s.Text[_s.Watch ? "net.role.watch" : "net.role.play"],
                        Row.Join => _s.Text["net.join_game"],
                        Row.Reconnect => _s.ReconnectText!,
                        Row.Debug => _s.Text["net.debug"],
                        _ => _s.Text["common.back"],
                    };
                    byte colour = row == Row.Delete && _s.Configs.IsNew ? UiColors.Dim : UiColors.Text;
                    canvas.Text(24, y, Short(label, 28), colour);
                }
                if (i == _s.Cursor && _s.Prompt == null) canvas.Marker(16, y);
            }

            bool typingHint = _s.Editing >= 0 && _s.Message == null;                 // E31.b: a paste's message shows while typing
            string hint = typingHint ? _s.Text["net.typing_hint"] : _s.Message ?? (_s.Current switch
            {
                Row.Transport when _s.Mednafen => _s.Text["net.med.hint"],
                Row.Transport => _s.Text["net.direct.hint"],
                Row.Password => _s.Text["net.med.secret"],
                Row.Key when _s.Mednafen => _s.Text["net.med.room"],
                Row.ConfigName => _s.Text["net.invite.shortcut"],
                Row.Invite => _s.Text[_s.CopyInvite ? "net.invite.copy_hint" : "net.invite.paste_hint"],
                Row.Host => _s.Text["net.invite.host_hint"],
                Row.Join when _s.Mednafen => _s.Text[_s.Watch ? "net.med.watch" : "net.med.enter"],
                _ => "",
            });
            int line = 0;
            foreach (string text in Wrap(hint, 30))
            {
                if (line == 3) break;
                canvas.Centred(MessageY + MessageStep * line++, text, _s.Message == null ? UiColors.Other : UiColors.Used);
            }

            if (_s.Prompt is { } prompt) DrawPrompt(canvas, prompt.First, prompt.Second);
        }

        /// <summary>E31.a: the question box in the kit's style (2 px frame as the locker room's, E18.j), centred over the menu.</summary>
        private void DrawPrompt(UiCanvas canvas, string first, string second)
        {
            // The complete destination must be visible, including the end of long DNS names.
            var lines = new List<string>();
            foreach (string part in first.Split('\n'))
            {
                if (!part.Contains(' ') && part.Length > 26)
                {
                    for (int i = 0; i < part.Length; i += 26) lines.Add(part.Substring(i, Math.Min(26, part.Length - i)));
                }
                else lines.AddRange(Wrap(part, 26));
            }
            lines.AddRange(Wrap(second, 26));
            int height = 34 + 10 * lines.Count, x = (canvas.Width - 224) / 2, y = 112 - height / 2;
            canvas.Fill(x, y, 224, height, UiColors.Background);
            canvas.Frame(x, y, 224, height, UiColors.Text);
            canvas.Frame(x + 1, y + 1, 222, height - 2, UiColors.Text);
            int buttons = y + height - 18;
            canvas.Text(56, buttons, _s.Text["menu.yes"], UiColors.Picked);
            canvas.Text(165, buttons, _s.Text["menu.no"], UiColors.Text);
            _s.Click(x + 3, buttons - 3, 108, 15, () => _s.Answer(true));
            _s.Click(x + 112, buttons - 3, 108, 15, () => _s.Answer(false));
            for (int i = 0; i < lines.Count; i++) canvas.Centred(y + 8 + 10 * i, lines[i], UiColors.Text);
        }

        private static string Short(string text, int chars) => text.Length <= chars ? text : text.Substring(0, chars);
    }
}
