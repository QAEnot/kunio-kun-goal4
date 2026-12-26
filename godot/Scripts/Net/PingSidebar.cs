using System;
using Godot;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

/// <summary>Read-only match roster. No controls take focus or intercept pad events.</summary>
public partial class PingSidebar : Node2D
{
    private NetClient _client = null!;
    private Strings _text = null!;
    private long _refreshAt;

    public static PingSidebar Attach(Node parent, NetClient client, Strings text)
    {
        var layer = new CanvasLayer { Layer = 90 };
        var table = new PingSidebar { _client = client, _text = text, Visible = false };
        layer.AddChild(table);
        parent.AddChild(layer);
        return table;
    }

    public override void _Process(double delta)
    {
        bool show = Godot.Input.IsKeyPressed(Key.Tab) && !PadReader.Blocked && _client.Players != null &&
            (_client.Match != null || NetSession.DebugRoom == null &&
                _client.Lobby?.Phase is LobbyPhase.TeamSelect or LobbyPhase.Tactics);
        if (show && (!Visible || _client.NowMs >= _refreshAt))
        {
            QueueRedraw();
            _refreshAt = _client.NowMs + 200;
        }
        Visible = show;
    }

    public override void _Draw()
    {
        if (_client.Lobby is not { } lobby || _client.Players is not { } players) return;
        int count = 0;
        foreach (LobbySlot slot in lobby.Slots)
            if (slot.PlayerId != 0) count++;
        if (count == 0) return;

        Vector2 view = GetViewportRect().Size;
        Font font = ThemeDB.FallbackFont;
        int size = Math.Clamp((int)(view.Y / 45), 10, 24);
        int row = size + size / 2, pad = size / 2;
        int width = Math.Min(14 * size, (int)view.X - 2 * pad), height = row * (count + 1) + 2 * pad;
        float x = view.X - width - pad, y = Mathf.Floor((view.Y - height) / 2);
        Color heading = new("9ad9ef"), own = new("ffdb75");
        DrawRect(new Rect2(x, y, width, height), new Color("091b2dc9"));
        y += pad;
        float baseline = (row - font.GetHeight(size)) / 2 + font.GetAscent(size);
        void Line(string name, string ping, Color color)
        {
            DrawString(font, new(x + 2 * size, y + baseline), name, HorizontalAlignment.Left, width - 7 * size, size, color);
            DrawString(font, new(x + width - 5 * size, y + baseline), ping, HorizontalAlignment.Right, 5 * size - pad, size, color);
        }
        Line(_text["net.ping.player"], _text["net.ping.title"], heading);
        y += row;
        DrawLine(new(x + pad, y), new(x + width - pad, y), new Color("8ed6ff65"));
        // Human numbers alternate between teams. Empty positions belong to the AI.
        for (int side = 0; side < 2; side++)
        {
            Color team = side == 0 ? new("70c7ff") : new("ff9b92");
            for (int i = side; i < lobby.Slots.Count; i += 2)
            {
                int id = lobby.Slots[i].PlayerId;
                if (id == 0) continue;
                int ms = _client.PingMs(id);
                bool mine = id == _client.PlayerId;
                if (mine) DrawRect(new Rect2(x, y, width, row), new Color("ffdb751c"));
                DrawString(font, new(x + pad, y + baseline), (i + 1).ToString(), HorizontalAlignment.Left, row, size, team);
                Line(NetWaiting.NameOf(players.Entries, id), ms < 0 ? "—" : ms.ToString(), mine ? own : Colors.White);
                y += row;
            }
        }
    }
}
