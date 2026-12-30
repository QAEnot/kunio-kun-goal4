using System;
using System.Linq;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Ui.Screens;

public sealed partial class SettingsMenuScreen
{
    private PlayerEntry[] _guests = [];
    private int[] _vacancies = [];
    private int _seatTeam;
    private SeatInvite? _invite;
    private bool _recipient;
    private bool HasSeats => _invite.HasValue || _guests.Length > 0 && _vacancies.Length > 0;
    internal event Action<byte[]>? SeatChosen;

    internal void ShowSeats(NetClient client)
    {
        if (client.Lobby is not { Phase: LobbyPhase.Match } lobby || client.Match == null) return;
        int id = client.PlayerId;
        var old = _invite;
        _invite = null;
        _guests = [];
        _vacancies = [];
        _recipient = false;
        if (lobby.Invitation is { } seat)
        {
            _recipient = seat.Guest == id;
            if (_recipient || seat.Captain == id) _invite = seat;
        }
        else if (lobby.CanRequestReturn(id) && client.Players != null)
        {
            _seatTeam = (client.HumanNumber - 1) & 1;
            _guests = client.Players.Entries.Where(p => lobby.CanInvite(p.PlayerId)).ToArray();
            int side = _seatTeam ^ lobby.Config.HostTeam;
            var lineup = lobby.Config.Lineup(_seatTeam);
            _vacancies = Enumerable.Range(0, TeamLineup.Positions).Where(p => lineup.Controllers[p] == 0 &&
                client.Match.Session.Match.HumanAt(side + 2 * p) <= 0).ToArray();
        }
        if (_recipient && _invite is { Accepted: false } && old == null) Open(Page.Seats);
        else if (Shown == Page.Seats) Open(HasSeats && old.HasValue == _invite.HasValue ? Page.Seats : Page.Main);
        else if (Shown == Page.Main) Relabel(Text);
    }

    private void BuildSeats(Strings t)
    {
        Elements.Add(new UiHeader(t[_recipient ? "seat.ask" : "seat.title"]) { Y = 20 });
        Elements.Add(new UiLabel(t["seat.when"], UiColors.Tab) { Y = 100 });
        void Reply(SeatAction action) => SeatChosen?.Invoke([(byte)action]);
        if (_invite is { } offer)
        {
            int number = TeamLineup.PositionNumber(offer.Team, offer.Position);
            Elements.Add(new UiLabel(t.Format("seat.place", offer.Team + 1, number), UiColors.Text) { Y = 62 });
            _y = 132;
            if (_recipient && !offer.Accepted)
            {
                AddAction("seatNo", t["seat.no"], () => Reply(SeatAction.Decline));
                AddAction("seatYes", t["seat.yes"], () => Reply(SeatAction.Accept));
            }
            else
            {
                AddAction("seatBack", t["common.back"], () => Open(Page.Main));
                AddAction("seatCancel", t[_recipient ? "seat.no" : "seat.cancel"], () => Reply(SeatAction.Decline));
            }
            return;
        }

        string ShortName(PlayerEntry p)
        {
            string label = $"{p.PlayerId} {p.Name}";
            while (UiCanvas.Measure(label) > 136) label = label[..^1];
            return label;
        }
        string SlotName(int p) => TeamLineup.PositionNumber(_seatTeam, p) + (p == 5 ? " " + t["results.keeper"] : "");
        var guest = new UiValueRow(t["seat.member"], _guests.Select(ShortName)) { Y = 52, ValueX = 104 };
        var position = new UiValueRow(t["seat.position"], _vacancies.Select(SlotName)) { Y = 74, ValueX = 104 };
        Elements.Add(guest);
        Elements.Add(position);
        _y = 132;
        AddAction("seatSend", t["seat.send"], () => SeatChosen?.Invoke(
            [(byte)SeatAction.Offer, _guests[guest.Selected].PlayerId, (byte)_vacancies[position.Selected]]));
        AddAction("seatBack", t["common.back"], () => Open(Page.Main));
    }
}
