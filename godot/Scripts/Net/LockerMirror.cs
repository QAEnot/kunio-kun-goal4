using System;
using System.Buffers.Binary;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Net;

/// <summary>One per locker visit. Only the captain publishes. Followers update the picture without driving the screen's commands.</summary>
public sealed class LockerMirror
{
    private LockerPreview? _last;
    private long _sentAt;

    public void Sync(NetClient client, UiScreen screen, bool captain)
    {
        if (!captain)
        {
            if (client.Preview is { } preview) Apply(screen, preview);
            return;
        }

        // Send changes at most 20 times/s. Refresh idle screens for returning teammates.
        long elapsed = NetSession.Now - _sentAt;
        if (_last != null && elapsed < 50) return;
        Span<byte> data = stackalloc byte[20];
        LockerPage page;
        switch (screen)
        {
            case LockerRoomScreen menu:
                page = LockerPage.Menu;
                data = data[..2];
                data[0] = (byte)menu.Cursor;
                data[1] = (byte)(menu.Refused ? 1 : 0);
                break;
            case TacticsScreen tactics:
                page = LockerPage.Tactics;
                tactics.WritePreview(data);
                break;
            case KitScreen kit:
                page = LockerPage.Kit;
                data = data[..3];
                data[0] = (byte)kit.Item;
                data[1] = kit.Pick.Field;
                data[2] = kit.Pick.Keeper;
                break;
            case MusicScreen music:
                page = LockerPage.Music;
                data = data[..4];
                BinaryPrimitives.WriteUInt16LittleEndian(data, (ushort)music.Group);
                BinaryPrimitives.WriteUInt16LittleEndian(data[2..], (ushort)music.Row);
                break;
            default:
                return;
        }
        if (elapsed < 1000 && _last?.Page == page && data.SequenceEqual(_last.State)) return;
        _sentAt = NetSession.Now;
        _last = new LockerPreview(page, data);
        client.Send(_last);
    }

    private static void Apply(UiScreen screen, LockerPreview preview)
    {
        var data = preview.State;
        switch (screen)
        {
            case LockerRoomScreen menu when preview.Page == LockerPage.Menu:
                menu.Follow(data[0], data[1] != 0);
                break;
            case TacticsScreen tactics when preview.Page == LockerPage.Tactics:
                tactics.Follow(data);
                break;
            case KitScreen kit when preview.Page == LockerPage.Kit:
                kit.Follow(data[0], new KitPick(data[1], data[2]));
                break;
            case MusicScreen music when preview.Page == LockerPage.Music:
                music.Follow(BinaryPrimitives.ReadUInt16LittleEndian(data), BinaryPrimitives.ReadUInt16LittleEndian(data[2..]));
                break;
        }
    }
}
