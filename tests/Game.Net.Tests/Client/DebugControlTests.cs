using System.Linq;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Lobbies;
using Kunio.Game.Net.Messages;
using Xunit;

namespace Kunio.Game.Net.Tests.Client;

/// <summary>E31.f: whom the debug room's player acts for, over the real <see cref="Lobby"/> rules.</summary>
public sealed class DebugControlTests
{
    private static readonly byte[] Hash = new byte[32];

    private static Lobby Room(int players)
    {
        uint seed = 1;
        var lobby = new Lobby(Hash, "debug", null, () => seed++);
        for (int id = 1; id <= players; id++)
        {
            lobby.Join(id, "p" + id);
            lobby.SetPeerInfo(id, Hash);
        }
        return lobby;
    }

    private static void Do(Lobby lobby, int player, LobbyAction action, int a = 0, int b = 0)
    {
        Assert.True(lobby.Apply(player, new LobbyRequest(action, a, b), out string reason), $"{player} {action} {a} {b}: {reason}");
    }

    private static void Pick(Lobby lobby, int captain)
    {
        LobbyDraft d = lobby.State.Draft;
        int side = d.Captain(0) == captain ? 0 : 1;
        Do(lobby, captain, LobbyAction.Select, d.List[0]);
        Do(lobby, captain, LobbyAction.Place, side, Enumerable.Range(0, 6).First(p => d.At(side, p) == 0));
    }

    private static void Team(Lobby lobby, int captain, int side, int team)
    {
        Assert.True(lobby.Edit(captain, new MenuEdit(MenuEditKind.TeamPick, lobby.Revision, new[] { (byte)side, (byte)team }), out string reason), reason);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(12)]
    public void FollowingTheSuggestionsTakesTheRoomToTheStart(int players)
    {
        Lobby lobby = Room(players);
        var control = new DebugControl();
        int acting = 1, switches = 0;
        for (int step = 0; step < 100 && !lobby.CanStart(out _); step++)
        {
            int next = control.Suggest(lobby.State, acting);
            if (next != 0) { acting = next; switches++; }
            LobbyState s = lobby.State;
            int side = DebugControl.Captain(s, 0) == acting ? 0 : 1;
            switch (s.Phase)
            {
                case LobbyPhase.Room:
                    if (s.Draft.List.Count > 0) Pick(lobby, acting);             // never "not your turn"
                    else Do(lobby, acting, LobbyAction.Ready);
                    break;
                case LobbyPhase.TeamSelect:
                    Team(lobby, acting, side, side == 0 ? 4 : 7);
                    Do(lobby, acting, LobbyAction.Ready);
                    foreach (int other in Followers(lobby)) Do(lobby, other, LobbyAction.Ready);
                    break;
                case LobbyPhase.Tactics:
                    Do(lobby, acting, LobbyAction.Ready);
                    foreach (int other in Followers(lobby)) Do(lobby, other, LobbyAction.Ready);
                    break;
            }
        }
        Assert.True(lobby.CanStart(out string why), why);
        Assert.Equal(players, lobby.State.Slots.Count(x => x.PlayerId != 0));     // everybody plays
        Assert.True(switches >= 3);
    }

    private static int[] Followers(Lobby lobby) =>
        lobby.State.Slots.Where(x => x.PlayerId != 0 && !x.Captain && !x.Ready).Select(x => (int)x.PlayerId).ToArray();

    [Fact]
    public void AManualSwitchStaysUntilTheRoomNeedsSomebodyElse()
    {
        Lobby lobby = Room(4);
        var control = new DebugControl();
        Assert.Equal(0, control.Suggest(lobby.State, 1));                         // side 0 picks first: the player already acts
        Assert.Equal(0, control.Suggest(lobby.State, 2));                         // switched by hand: not pulled back
        Pick(lobby, 1);
        Assert.Equal(2, control.Suggest(lobby.State, 1));                         // side 1's turn
        Assert.Equal(0, control.Suggest(lobby.State, 2));
    }

    [Fact]
    public void AResetIsAnsweredByTheOtherCaptain()
    {
        Lobby lobby = Room(4);
        var control = new DebugControl();
        control.Suggest(lobby.State, 1);
        Do(lobby, 1, LobbyAction.ResetAsk);
        Assert.Equal(2, control.Suggest(lobby.State, 1));
        Do(lobby, 2, LobbyAction.ResetAnswer, 1);
        Assert.Equal(1, control.Suggest(lobby.State, 2));
    }
}
