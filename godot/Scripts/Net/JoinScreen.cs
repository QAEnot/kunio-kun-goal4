using System;
using System.Globalization;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

/// <summary>
/// E5.m: the network game's first screen: server address, port, room key (masked) and the player's name; "Host" starts the in-client
/// server (<see cref="NetSession.StartHost"/>) on the port and joins it over loopback, "Join" connects to the address. The fields are
/// remembered in <c>user://netplay.cfg</c> (the key too: it is the player's own room key, kept on their machine only).
/// </summary>
public partial class JoinScreen : Control
{
    public const string ScenePath = "res://Scenes/Join.tscn";
    private const string ConfigPath = "user://netplay.cfg";

    private LineEdit _address = null!, _port = null!, _key = null!, _name = null!;
    private Label _message = null!;
    private Strings _text = null!;

    /// <summary>A message for the next time the screen opens (why the last connection ended).</summary>
    public static string? Notice { get; set; }

    public override void _Ready()
    {
        _text = ClientText.For(new SettingsStore().Load());
        var config = new ConfigFile();
        config.Load(ConfigPath);
        var column = GetNode<VBoxContainer>("%Column");
        column.AddChild(new Label { Text = _text["net.title"] });
        _address = Field(column, "net.address", (string)config.GetValue("net", "address", "127.0.0.1"));
        _port = Field(column, "net.port", ((int)config.GetValue("net", "port", NetSession.DefaultPort)).ToString(CultureInfo.InvariantCulture));
        _key = Field(column, "net.key", (string)config.GetValue("net", "key", ""));
        _key.Secret = true;
        _name = Field(column, "net.name", (string)config.GetValue("net", "name", System.Environment.UserName));
        var row = new HBoxContainer();
        var host = new Button { Text = _text["net.host"] };
        host.Pressed += () => Go(hosting: true);
        var join = new Button { Text = _text["net.join"] };
        join.Pressed += () => Go(hosting: false);
        var back = new Button { Text = _text["common.back"] };
        back.Pressed += () => { NetSession.Leave(); GetTree().ChangeSceneToFile("res://Scenes/Boot.tscn"); };
        row.AddChild(host);
        row.AddChild(join);
        if (NetSession.LastRoom is { } last && NetSession.Host == null)
        {
            // E5.k: the connection dropped; within 5 minutes the server gives the slot back to the same token.
            var again = new Button { Text = _text.Format("net.reconnect", last.Address, last.Port) };
            again.Pressed += () =>
            {
                NetSession.Join(last.Address, last.Port, last.Key, last.Name, last.Token);
                GetTree().ChangeSceneToFile(LobbyScreen.ScenePath);
            };
            row.AddChild(again);
        }
        row.AddChild(back);
        column.AddChild(row);
        _message = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        column.AddChild(_message);
        if (KunioSession.Prg is null) { _message.Text = _text["match.no_data"]; host.Disabled = join.Disabled = true; }
        if (Notice != null) { _message.Text = Notice; Notice = null; }
    }

    private LineEdit Field(VBoxContainer column, string label, string value)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = _text[label], CustomMinimumSize = new Vector2(180, 0) });
        var edit = new LineEdit { Text = value, CustomMinimumSize = new Vector2(320, 0) };
        row.AddChild(edit);
        column.AddChild(row);
        return edit;
    }

    private void Go(bool hosting)
    {
        string key = _key.Text.Trim(), name = _name.Text.Trim(), address = _address.Text.Trim();
        if (!int.TryParse(_port.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int port) || port < 1 || port > 65535)
        { _message.Text = _text["net.bad_port"]; return; }
        if (key.Length == 0) { _message.Text = _text["net.no_key"]; return; }
        if (name.Length == 0 || System.Text.Encoding.UTF8.GetByteCount(name) > 32) { _message.Text = _text["net.bad_name"]; return; }
        var config = new ConfigFile();
        config.SetValue("net", "address", address);
        config.SetValue("net", "port", port);
        config.SetValue("net", "key", key);
        config.SetValue("net", "name", name);
        config.Save(ConfigPath);
        try
        {
            if (hosting)
            {
                NetSession.Leave();
                NetSession.StartHost(port, key, name.Length <= 26 ? name + "'s room" : name);
                address = "127.0.0.1";
            }
            NetSession.Join(address, port, key, name);
        }
        catch (Exception e) when (e is InvalidOperationException or System.Net.Sockets.SocketException or FormatException)
        {
            _message.Text = _text.Format("net.failed", e.Message);
            NetSession.Leave();
            return;
        }
        GetTree().ChangeSceneToFile(LobbyScreen.ScenePath);
    }
}
