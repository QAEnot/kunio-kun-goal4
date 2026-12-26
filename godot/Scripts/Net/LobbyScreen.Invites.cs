using System;
using System.IO;
using System.Text;
using Godot;
using Input = Kunio.Client.Input;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

public partial class LobbyScreen
{
    private bool _shareChecked;
    private Button? _inviteButton;
    private ConfirmationDialog? _share;
    private Label? _shareStatus;
    private Action<RoomInvite>? _deliver;
    private long _deadline;

    private void ShowInvites()
    {
        if (_client?.Lobby == null || NetSession.DebugRoom != null) return;
        if (NetSession.SmokeSeconds > 0)
        {
            if (!_shareChecked && _shown == Overlay.Draft)
            {
                _shareChecked = true;
                ShowShareDialog();
                if (_share is not { Visible: true }) throw new InvalidOperationException("No invitation controls");
                _share.Hide();
                InviteHub.Smoke(this);
            }
            return;
        }
        if (_inviteButton == null)
        {
            _inviteButton = new Ui.GameButton { Caption = _text["invite.button"] + "  F6", FocusMode = FocusModeEnum.None };
            _inviteButton.Pressed += ShowShareDialog;
            AddChild(_inviteButton);
        }
        _inviteButton.Visible = _shown is Overlay.Draft or Overlay.None or Overlay.Wait;
        MoveChild(_inviteButton, -1);
        if (_deadline > 0 && NetSession.Now > _deadline)
        {
            _deliver = null;
            ShareResult(_text["invite.timeout"]);
        }
    }

    private void ShareResult(string text)
    {
        _deadline = 0;
        if (_share == null) return;
        _share.GetOkButton().Disabled = false;
        _shareStatus!.Text = text;
        _share.ResetSize();
    }

    private void InviteReply(Message message)
    {
        if (message is not InviteMessage reply || _deadline == 0 || _share == null) return;
        _deadline = 0;
        var deliver = _deliver;
        _deliver = null;
        if (reply.Action == InviteAction.Granted && deliver != null &&
            RoomInvite.Temporary(NetSession.ShareAddress, NetSession.SharePort.ToString(), reply.Credential) is { } ticket)
            deliver(ticket);
        else ShareResult(_text[reply.Action == InviteAction.Revoked ? "invite.revoked" : "invite.failed"]);
    }

    private void ShowShareDialog()
    {
        if (_share != null || _client == null || Input.PadReader.Blocked) return;
        bool issue = !NetSession.Mednafen && !NetSession.ShareTicket;
        var dialog = new ConfirmationDialog { Title = _text["invite.button"], OkButtonText = _text["invite.create"],
            Exclusive = true, DialogHideOnOk = false };
        Ui.GameButton.StyleDialog(dialog);
        _share = dialog;
        AddChild(dialog);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(410, 0) };
        dialog.AddChild(box);
        OptionButton Options(VBoxContainer container, string label, params string[] labels)
        {
            container.AddChild(new Label { Text = _text[label] });
            var choices = new OptionButton();
            foreach (string item in labels) choices.AddItem(_text[item]);
            container.AddChild(choices);
            return choices;
        }

        box.AddChild(new Label { Text = _text["invite.endpoint"] });
        var host = new LineEdit { Text = NetSession.ShareAddress, MaxLength = 64, Editable = NetSession.Host != null && issue };
        box.AddChild(host);
        var format = Options(box, "invite.format", "invite.file", "net.invite.copy", "invite.link", "invite.code");
        format.SetItemDisabled(3, !issue || InviteDirectory.Address == null);
        var permanent = new CheckBox { Text = _text["invite.permanent"], Visible = issue };
        box.AddChild(permanent);
        var scope = new VBoxContainer { Visible = issue };
        box.AddChild(scope);
        var ttl = Options(scope, "invite.ttl", "invite.15m", "invite.1h", "invite.24h");
        ttl.Select(1);
        var uses = Options(scope, "invite.uses", "invite.once", "invite.team", "invite.unlimited");
        var watch = new CheckBox { Text = _text["invite.watch"] };
        scope.AddChild(watch);
        var revoke = new Ui.GameButton { Caption = _text["invite.revoke"] };
        scope.AddChild(revoke);
        var warning = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        box.AddChild(warning);
        _shareStatus = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        box.AddChild(_shareStatus);
        void Refresh()
        {
            scope.Visible = issue && !permanent.ButtonPressed;
            if (permanent.ButtonPressed && format.Selected == 3) format.Select(0);
            format.SetItemDisabled(3, !scope.Visible || InviteDirectory.Address == null);
            warning.Text = _text[NetSession.ShareTicket ? "invite.forward" : !scope.Visible ? "net.invite.private" :
                format.Selected == 3 ? "invite.disclose" : "invite.private"];
            dialog.ResetSize();
        }
        permanent.Toggled += _ => Refresh();
        format.ItemSelected += _ => Refresh();
        void Send(InviteMessage request)
        {
            _deadline = NetSession.Now + 6000;
            dialog.GetOkButton().Disabled = true;
            _shareStatus!.Text = "…";
            _client.Send(request);
        }
        revoke.Pressed += () =>
        {
            if (_deadline == 0) Send(new InviteMessage(InviteAction.RevokeMine));
        };
        dialog.Confirmed += () =>
        {
            if (_deadline != 0) return;
            var config = new NetConfig { Address = host.Text, Port = NetSession.SharePort.ToString(),
                Mednafen = NetSession.Mednafen, Key = NetSession.ShareKey };
            var room = NetSession.ShareTicket ? RoomInvite.Temporary(config.Address, config.Port, config.Key) : RoomInvite.From(config);
            if (room == null) { ShareResult(_text["net.invite.need"]); return; }
            NetSession.ShareAddress = room.Address;
            int output = format.Selected;
            if (!scope.Visible) Deliver(room, output);
            else
            {
                _deliver = ticket => Deliver(ticket, output);
                Send(new InviteMessage(InviteAction.Issue, new[] { 15, 60, 1440 }[ttl.Selected],
                    new[] { 1, 12, 0 }[uses.Selected], watch.ButtonPressed));
            }
        };
        dialog.VisibilityChanged += () =>
        {
            if (dialog.Visible) return;
            _share = null;
            _shareStatus = null;
            _deliver = null;
            _deadline = 0;
            Input.PadReader.Block(false);
            dialog.QueueFree();
        };
        Refresh();
        Input.PadReader.Block(true);
        dialog.PopupCentered();
    }

    private async void Deliver(RoomInvite invite, int format)
    {
        if (format == 0)
        {
            try
            {
                string folder = OS.GetSystemDir(OS.SystemDir.Downloads);
                if (string.IsNullOrEmpty(folder)) throw new IOException();
                string name = $"Kunio-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..4]}.kunio";
                using (var file = new FileStream(Path.Combine(folder, name), FileMode.CreateNew, System.IO.FileAccess.Write))
                    file.Write(Encoding.UTF8.GetBytes(invite.Encode()));
                ShareResult(_text["invite.saved"] + "\n" + name);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            { ShareResult(_text["invite.failed"]); }
            return;
        }
        string? value = format == 2 ? invite.Link() : invite.Encode();
        if (format == 3)
        {
            var dialog = _share;
            if (dialog != null) dialog.GetOkButton().Disabled = true;
            value = await InviteDirectory.Exchange(value, true);
            if (!IsInstanceValid(this) || dialog == null || dialog != _share) return;
            if (value == null) { ShareResult(_text["invite.failed"]); return; }
        }
        DisplayServer.ClipboardSet(value);
        ShareResult(DisplayServer.ClipboardGet() == value ?
            format == 3 ? value + "  ·  " + _text["invite.minutes"] : _text["net.invite.copied"] : _text["net.invite.copy_failed"]);
    }
}
