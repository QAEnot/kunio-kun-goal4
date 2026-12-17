using System;
using System.Linq;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Client;

namespace Kunio.Client.Net;

/// <summary>
/// E31.f: Пинг и потери over the debug room's lobby: <see cref="NetDebugMenuScreen"/> with the room's bots; every change goes to the
/// bot's link at once (<see cref="NetSession.DebugBot.Set"/>) and is stored like on the debug screen. Назад or B closes it.
/// </summary>
public partial class NetDebugLagView : UiScreenView
{
    private NetDebugMenuScreen _menu = null!;

    public NetDebugMenuScreen Menu => _menu;

    public event Action? Close;

    protected override byte Tune => 0;

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        Strings text = ClientText.For(settings);
        DebugRoomSettings lags = NetDebugScreen.Load();                           // the bots past the room's keep their stored values
        lags.Count = NetSession.Bots.Count;
        for (int i = 0; i < NetSession.Bots.Count; i++) lags.Bots[i] = NetSession.Bots[i].Values.Clone();
        _menu = new NetDebugMenuScreen(text, lags, NetSession.Bots.Select(b => b.Name).ToArray(), inRoom: true);
        _menu.Changed += () =>
        {
            for (int i = 0; i < NetSession.Bots.Count; i++) NetSession.Bots[i].Set(lags.Bots[i].Ping, lags.Bots[i].Jitter, lags.Bots[i].Loss);
            NetDebugScreen.Store(lags);
        };
        _menu.Chosen += item =>
        {
            if (item == NetDebugMenuScreen.Item.Back) Close?.Invoke();
            else _menu.Message = text["net.debug.applied"];
        };
        return _menu;
    }
}
