using Godot;
using Kunio.Client.Net;
using Kunio.Client.Settings;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Boot;

/// <summary>
/// E22.g: Ctrl+R anywhere is the console's Reset (decision 2026-12-09): the match or menu is dropped and the game starts again at the
/// first screen (the boot menu, E25.y) with the menus' defaults (<see cref="KunioSession.ResetGame"/>); the loaded pack stays. In a network game (a client or
/// a host of this process) it asks first and leaves the room. Nothing happens before the game data is loaded (the boot screen).
/// Lives on the scene tree's root (added once by the boot scene), so it survives the scene changes and works while the tree is paused.
/// </summary>
public partial class ResetKey : Node
{
    private ConfirmationDialog? _confirm;

    /// <summary>The one on the root, or null before the boot scene added it.</summary>
    public static ResetKey? Instance { get; private set; }

    /// <summary>Adds the handler to the root once.</summary>
    public static void Install(SceneTree tree)
    {
        if (Instance != null) return;
        Instance = new ResetKey { Name = "ResetKey", ProcessMode = ProcessModeEnum.Always };
        tree.Root.CallDeferred(Node.MethodName.AddChild, Instance);
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>True for the Ctrl+R press (not a repeat).</summary>
    public static bool IsReset(InputEvent e) =>
        e is InputEventKey { Pressed: true, Echo: false } key && key.CtrlPressed && (key.Keycode == Key.R || key.PhysicalKeycode == Key.R);

    public override void _Input(InputEvent e)
    {
        if (!IsReset(e)) return;
        GetViewport().SetInputAsHandled();
        Request();
    }

    /// <summary>Ctrl+R: a reset, after a confirmation in a network game.</summary>
    public void Request()
    {
        if (KunioSession.Prg == null || GetTree().CurrentScene is RomPicker { Loading: true }) return;
        if (NetSession.Client == null && NetSession.Host == null) { Reset(); return; }
        if (_confirm is { Visible: true }) return;
        Strings text = ClientText.For(new SettingsStore().Load());
        if (_confirm == null)
        {
            _confirm = new ConfirmationDialog { ProcessMode = ProcessModeEnum.Always, Exclusive = true };
            Ui.GameButton.StyleDialog(_confirm);
            _confirm.Confirmed += Reset;
            AddChild(_confirm);
        }
        _confirm.Title = text["reset.title"];
        _confirm.DialogText = text["reset.confirm_net"];
        _confirm.OkButtonText = text["reset.ok"];
        _confirm.CancelButtonText = text["reset.cancel"];
        _confirm.PopupCentered();
    }

    /// <summary>The network game's question is open.</summary>
    public bool Asking => _confirm is { Visible: true };

    /// <summary>Closes the question without a reset (Остаться; the netplay smoke).</summary>
    public void Cancel() => _confirm?.Hide();

    /// <summary>Drops the match, the menus' state and the room (if any), and opens the boot menu (E25.y).</summary>
    public void Reset()
    {
        _confirm?.Hide();
        SettingsOverlay.Instance?.Close();                                     // E22.f
        bool net = NetSession.Client != null || NetSession.Host != null;
        NetSession.Leave();
        KunioSession.ResetGame();
        GetTree().Paused = false;
        GD.Print($"KUNIO RESET from {GetTree().CurrentScene?.Name ?? "-"}{(net ? " (left the room)" : "")}");
        GetTree().ChangeSceneToFile(OptionsScreen.BootScene);
    }
}
