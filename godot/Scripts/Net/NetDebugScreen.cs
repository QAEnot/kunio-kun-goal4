using System.Collections.Generic;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Client;

namespace Kunio.Client.Net;

/// <summary>
/// E31.e: the debug mode's view (<see cref="NetDebugMenuScreen"/>): the settings live in <c>user://netdebug.cfg</c>
/// (<see cref="DebugRoomSettings"/>, stored on every change); the bots' names are drawn once per opening and kept for the room;
/// Начать hosts the debug room (<see cref="NetSession.StartDebug"/>) with the player name of the network screen's config and opens the
/// lobby; Назад goes back to the network screen.
/// </summary>
public partial class NetDebugScreen : UiScreenView
{
    public const string ScenePath = "res://Scenes/NetDebug.tscn";
    private const string ConfigPath = "user://netdebug.cfg";

    /// <summary>The player's name for the room (set by the network screen before it opens this one).</summary>
    public static string PlayerName { get; set; } = "";

    /// <summary>E31.e smoke: these settings instead of the stored ones; nothing is written then.</summary>
    public static DebugRoomSettings? Preset { get; set; }

    private Strings _text = null!;
    private NetDebugMenuScreen _menu = null!;
    private int _seed;

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        _text = ClientText.For(settings);
        _seed = (int)(Time.GetTicksUsec() & 0x7FFFFFFF);
        _menu = new NetDebugMenuScreen(_text, Preset ?? Load(), DebugRoomSettings.Names(DebugRoomSettings.MaxBots, _seed));
        _menu.Changed += () => Store(_menu.Settings);
        _menu.Chosen += Choose;
        return _menu;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } shots && ++_frames == 3)
        {
            System.IO.Directory.CreateDirectory(shots);
            SavePng(System.IO.Path.Combine(shots, "e31e-debug.png"));         // E31.e: development screenshot
        }
    }

    private int _frames;

    private void Choose(NetDebugMenuScreen.Item item)
    {
        switch (item)
        {
            case NetDebugMenuScreen.Item.Apply:
                _menu.Message = _text["net.debug.applied"];
                break;
            case NetDebugMenuScreen.Item.Back:
                GetTree().ChangeSceneToFile(JoinScreen.ScenePath);
                break;
            case NetDebugMenuScreen.Item.Start:
                if (KunioSession.Prg is null || KunioSession.Content is null) { _menu.Message = _text["net.needs_pack"]; return; }
                Store(_menu.Settings);
                string name = PlayerName.Trim().Length > 0 ? PlayerName.Trim() : "player";
                try { NetSession.StartDebug(_menu.Settings, _menu.Names, name, _seed); }
                catch (System.Exception e) when (e is System.InvalidOperationException or System.Net.Sockets.SocketException)
                {
                    _menu.Message = _text.Format("net.failed", e.Message);
                    NetSession.Leave();
                    return;
                }
                GetTree().ChangeSceneToFile(LobbyScreen.ScenePath);
                break;
        }
    }

    /// <summary>The stored settings (defaults when none).</summary>
    public static DebugRoomSettings Load()
    {
        var file = new ConfigFile();
        file.Load(ConfigPath);
        var sections = new Dictionary<string, IReadOnlyDictionary<string, string>>();
        foreach (string section in file.GetSections())
        {
            var keys = new Dictionary<string, string>();
            foreach (string key in file.GetSectionKeys(section)) keys[key] = file.GetValue(section, key).ToString();
            sections[section] = keys;
        }
        return DebugRoomSettings.FromSections(sections);
    }

    /// <summary>Writes the settings (also from the lobby's panel, <see cref="NetDebugLagView"/>).</summary>
    public static void Store(DebugRoomSettings settings)
    {
        if (Preset != null) return;
        var file = new ConfigFile();
        foreach (var section in settings.ToSections())
            foreach (var key in section.Value) file.SetValue(section.Key, key.Key, key.Value);
        file.Save(ConfigPath);
    }
}
