using System;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;

namespace Kunio.Client.Net;

/// <summary>E22.l: shows <see cref="RoomInfoScreen"/> when no game screen covers the lobby; <see cref="LobbyScreen"/> fills it and
/// takes its actions (<see cref="Chosen"/>).</summary>
public partial class RoomInfoView : UiScreenView
{
    public RoomInfoScreen Info => (RoomInfoScreen)Screen;

    public event Action<string>? Chosen;

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        var screen = new RoomInfoScreen(ClientText.For(settings));
        screen.Chosen += id => Chosen?.Invoke(id);
        return screen;
    }
}
