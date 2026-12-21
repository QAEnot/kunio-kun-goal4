using Godot;
using Kunio.Client.Input;
using Kunio.Client.Net;
using Kunio.Client.Settings;

namespace Kunio.Client.Boot;

/// <summary>
/// E22.f: Esc anywhere opens the settings (E22.e's screen) over the current screen; E25.aa (developer 2026-12-16): F1 anywhere, Esc only where
/// no menu screen is shown (the match: in the menus Esc is B, <see cref="UiScreenView.MenuShown"/>). Leaving them (Назад, B on the first row, Esc) returns
/// where the player was (decision 2026-12-09). An offline game pauses the tree meanwhile; a network game keeps running and the own
/// pads send nothing (<see cref="PadReader.Block"/>), and the main page has "Покинуть комнату". Not over the boot's own settings scene
/// nor while Ctrl+R's question is open. Lives on the root (added once by the boot scene), so it survives scene changes.
/// </summary>
public partial class SettingsOverlay : Node
{
    private CanvasLayer? _layer;
    private OptionsScreen? _view;
    private bool _paused;

    public static SettingsOverlay? Instance { get; private set; }

    /// <summary>The settings are open over the game.</summary>
    public static bool IsOpen => Instance?._view != null;

    /// <summary>Local options that can follow the player into an already running match.</summary>
    public static event System.Action<ClientSettings>? Applied;

    /// <summary>The open settings view (the smoke steers it), or null.</summary>
    public OptionsScreen? View => _view;

    public static void Install(SceneTree tree)
    {
        if (Instance != null) return;
        Instance = new SettingsOverlay { Name = "SettingsOverlay", ProcessMode = ProcessModeEnum.Always };
        tree.Root.CallDeferred(Node.MethodName.AddChild, Instance);
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
    }

    private static bool InRoom => NetSession.Client != null || NetSession.Host != null;

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        bool f1 = key.Keycode == Key.F1 || key.PhysicalKeycode == Key.F1, esc = key.Keycode == Key.Escape || key.PhysicalKeycode == Key.Escape;
        if (!f1 && !(esc && !Kunio.Client.Ui.UiScreenView.MenuShown)) return;
        if (_view != null) return;                                              // the open view handles its own Esc
        if (GetTree().CurrentScene is OptionsScreen or RomPicker { Loading: true } || ResetKey.Instance?.Asking == true) return;
        GetViewport().SetInputAsHandled();
        Open();
    }

    /// <summary>Opens the settings over the current screen.</summary>
    public void Open()
    {
        if (_view != null) return;
        _layer = new CanvasLayer { Layer = 100, ProcessMode = ProcessModeEnum.Always };
        _view = new OptionsScreen { Overlay = true, InRoom = InRoom, ProcessMode = ProcessModeEnum.Always };
        _view.Closed += () =>
        {
            Applied?.Invoke(_view.Settings);
            Close();
        };
        _view.LeaveRoom += LeaveRoom;
        PadReader.Block(true);
        _paused = !InRoom && !GetTree().Paused;
        if (_paused) GetTree().Paused = true;
        _layer.AddChild(_view);
        AddChild(_layer);
        GD.Print($"KUNIO SETTINGS open over {GetTree().CurrentScene?.Name ?? "-"}{(InRoom ? " (room, running)" : _paused ? " (paused)" : "")}");
    }

    /// <summary>Closes the settings (already saved by the view) and goes on where the player was.</summary>
    public void Close()
    {
        if (_view == null) return;
        PadBindings saved = _view.Menu.Bindings;
        _layer!.QueueFree();
        _layer = null;
        _view = null;
        if (_paused) GetTree().Paused = false;
        _paused = false;
        PadReader.Block(false, saved);
        GD.Print("KUNIO SETTINGS closed");
    }

    private void LeaveRoom()
    {
        Close();
        NetSession.Leave();
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, JoinScreen.ScenePath);
    }
}
