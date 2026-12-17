using System;
using System.Collections.Generic;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E22.l: the network game's first screen in the UI kit (E5.m made it with Godot controls): the fields Адрес, Порт, Ключ (shown as
/// stars) and Имя, then Создать, Подключиться, Переподключиться (when a dropped room can be rejoined) and Назад; a message under them.
/// Up/Down move the cursor; A on a field starts typing into it (<see cref="Editing"/>: the view feeds the keyboard with
/// <see cref="Type"/> and <see cref="Erase"/>, Enter or Esc ends it, <see cref="EndEdit"/>); A on an action raises <see cref="Chosen"/>;
/// B is Назад.
/// <para>E30.d: the row Роль under the fields switches Играть / Смотреть (<see cref="Watch"/>, A or Left/Right): the Hello role wish
/// (docs/UPDATES.md §5).</para>
/// </summary>
public sealed class JoinMenuScreen : UiScreen
{
    public enum Row { Address, Port, Key, Name, Role, Host, Join, Reconnect, Back }

    public const int Fields = 4, ValueChars = 17;
    private const int Top = 40, RowStep = 16, ValueX = 112, MessageY = 192, MessageStep = 11;
    private static readonly string[] Labels = { "net.address", "net.port", "net.key", "net.name" };
    private static readonly int[] Limits = { 64, 5, 32, 32 };
    private readonly string[] _values = new string[Fields];

    public JoinMenuScreen(Strings text, string address, string port, string key, string name, string? reconnect, bool watch = false) : base(text)
    {
        Watch = watch;
        _values[0] = address;
        _values[1] = port;
        _values[2] = key;
        _values[3] = name;
        ReconnectText = reconnect;
        Init();
    }

    /// <summary>The label of Переподключиться (with the room's address), null: the row is not shown.</summary>
    public string? ReconnectText { get; }

    public int Cursor { get; private set; }

    /// <summary>E30.d: Смотреть chosen (join as a spectator), else Играть.</summary>
    public bool Watch { get; set; }

    /// <summary>The field being typed into, -1 for none.</summary>
    public int Editing { get; private set; } = -1;

    /// <summary>Frames since the screen opened (the typing cursor blinks).</summary>
    public long Frame { get; set; }

    /// <summary>The message under the menu (why something failed), null for none.</summary>
    public string? Message { get; set; }

    public string Value(Row field) => _values[(int)field];

    /// <summary>Host, Join, Reconnect or Back chosen.</summary>
    public event Action<Row>? Chosen;

    /// <summary>A field starts (true) or stops (false) taking the keyboard.</summary>
    public event Action<bool>? EditChanged;

    private IReadOnlyList<Row> Rows()
    {
        var rows = new List<Row> { Row.Address, Row.Port, Row.Key, Row.Name, Row.Role, Row.Host, Row.Join };
        if (ReconnectText != null) rows.Add(Row.Reconnect);
        rows.Add(Row.Back);
        return rows;
    }

    public Row Current => Rows()[Cursor];

    protected override void Build()
    {
        Elements.Add(new UiHeader(Text["net.menu_title"]) { Y = 16, X = 64 });
        Elements.Add(new Menu(this));
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if (Editing >= 0) return true;
        int count = Rows().Count;
        if ((pressed & PadBits.Up) != 0) Cursor = (Cursor + count - 1) % count;
        if ((pressed & PadBits.Down) != 0) Cursor = (Cursor + 1) % count;
        if (Current == Row.Role && (pressed & (PadBits.A | PadBits.Start | PadBits.Left | PadBits.Right)) != 0)
        {
            Watch = !Watch;
            Message = null;
        }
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

    /// <summary>A typed character goes into the field being edited (the port takes digits only; each field has a length limit).</summary>
    public void Type(char c)
    {
        if (Editing < 0 || char.IsControl(c)) return;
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

    /// <summary>E30.i: replaces the address, the port and the key (a restart's <c>--join</c>: the key is asked again).</summary>
    public void Fill(string address, string port, string key)
    {
        _values[(int)Row.Address] = address.Length > Limits[0] ? address[..Limits[0]] : address;
        _values[(int)Row.Port] = port;
        _values[(int)Row.Key] = key;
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
            IReadOnlyList<Row> rows = _s.Rows();
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                int y = Top + RowStep * i + (i > Fields ? 8 : 0);       // E30.d: Роль sits with the fields
                if (row == Row.Role)
                {
                    canvas.Text(24, y, _s.Text["net.role"], UiColors.Other);
                    canvas.Text(ValueX, y, "◀ " + _s.Text[_s.Watch ? "net.role.watch" : "net.role.play"] + " ▶", UiColors.Text);
                }
                else if ((int)row < Fields)
                {
                    canvas.Text(24, y, _s.Text[Labels[(int)row]], UiColors.Other);
                    string value = _s._values[(int)row];                                   // E22.r: the key is shown (developer, 2026-12-15)
                    bool editing = _s.Editing == (int)row;
                    if (editing && _s.Frame / 16 % 2 == 0) value += "_";
                    if (value.Length > ValueChars) value = value.Substring(value.Length - ValueChars);
                    canvas.Text(ValueX, y, value, editing ? UiColors.Used : UiColors.Text);
                }
                else
                {
                    string label = row switch
                    {
                        Row.Host => _s.Text["net.host"],
                        Row.Join => _s.Text["net.join"],
                        Row.Reconnect => _s.ReconnectText!,
                        _ => _s.Text["common.back"],
                    };
                    canvas.Text(24, y, Short(label, 28), UiColors.Text);
                }
                if (i == _s.Cursor) canvas.Marker(16, y);
            }

            string hint = _s.Editing >= 0 ? _s.Text["net.typing_hint"] : _s.Message ?? "";
            int line = 0;
            foreach (string text in Wrap(hint, 30))
            {
                if (line == 3) break;
                canvas.Centred(MessageY + MessageStep * line++, text, _s.Editing >= 0 ? UiColors.Other : UiColors.Used);
            }
        }

        private static string Short(string text, int chars) => text.Length <= chars ? text : text.Substring(0, chars);
    }
}
