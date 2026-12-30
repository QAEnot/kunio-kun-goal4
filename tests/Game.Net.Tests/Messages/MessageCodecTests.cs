using System.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Net.Tests.Messages;

/// <summary>E5.c: the binary form of every message of NETPLAY.md §3.</summary>
public sealed class MessageCodecTests
{
    private readonly ITestOutputHelper _output;

    public MessageCodecTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void RestartDataMustDescribeTheSameFixture()
    {
        var live = new MatchConfig();
        LobbyState RoundTrip(MatchOpening opening)
        {
            var lobby = new LobbyState(0, new LobbySlot[12], 0, new byte[32], live, new Series(1), LobbyPhase.Match, "")
                { Opening = opening };
            return (LobbyState)MessageCodec.Read(MessageCodec.ToBytes(lobby));
        }
        Assert.Equal(live.ToBytes(), RoundTrip(new MatchOpening(live)).Opening!.Config.ToBytes());
        Assert.Throws<FormatException>(() => RoundTrip(new MatchOpening(new MatchConfig(2, 1))));
        Assert.Throws<FormatException>(() => RoundTrip(new MatchOpening(new MatchConfig(hostTeam: 1))));
        Assert.Throws<FormatException>(() => RoundTrip(new MatchOpening(new MatchConfig(team1: 2))));
        Assert.Throws<FormatException>(() => RoundTrip(new MatchOpening(live, 4, "invalid")));
        Assert.Throws<FormatException>(() => RoundTrip(new MatchOpening(live, 128)));
    }

    private static byte[] Bytes(Random random, int length)
    {
        var bytes = new byte[length];
        random.NextBytes(bytes);
        return bytes;
    }

    /// <summary>Up to 32 UTF-8 bytes, Latin and Cyrillic (2-byte) letters mixed.</summary>
    // E25.w: a mod version is one plain ASCII name segment (ModOffer.ValidVersion), 1..32 characters starting with a digit.
    private static string Version(Random random)
    {
        const string chars = "0123456789.abcXYZ_+-";
        return random.Next(10).ToString() + new string(Enumerable.Range(0, random.Next(32)).Select(_ => chars[random.Next(chars.Length)]).ToArray());
    }

    private static string Text(Random random, bool full = false)
    {
        var text = new StringBuilder();
        while (true)
        {
            char c = random.Next(3) == 0 ? (char)('А' + random.Next(32)) : (char)('a' + random.Next(26));
            if (Encoding.UTF8.GetByteCount(text.ToString() + c) > 32) break;
            text.Append(c);
            if (!full && random.Next(8) == 0) break;
        }
        return text.ToString();
    }

    private static MatchConfig Config(Random random)
    {
        int team0 = random.Next(MatchConfig.TeamCount), team1 = (team0 + 1 + random.Next(MatchConfig.TeamCount - 1)) % MatchConfig.TeamCount;
        return new MatchConfig(humans0: random.Next(7), humans1: random.Next(7), overtimeSeconds: random.Next(30, 601),
            halfSeconds: random.Next(120, 601), humidity: 20 * random.Next(6), rain: random.Next(5), wind: random.Next(5),
            team0: team0, team1: team1, viewRule: (ClassicViewRule)random.Next(3),
            replaySeconds: random.Next(2, 6), replaySlowdown: random.Next(1, 5));
    }

    // E20.e: random match kits (every colour kind, names up to 16 characters).

    private static LobbyDraft NewDraft(Random r)
    {
        var at = new int[2, 6];
        for (int side = 0; side < 2; side++)
            for (int p = 0; p < 6; p++) at[side, p] = r.Next(33);
        int[] list = Enumerable.Range(0, r.Next(33)).Select(_ => r.Next(33)).ToArray();
        return new LobbyDraft(list, at, r.Next(33), r.Next(33), r.Next(2), r.Next(13), r.Next(13), r.Next(33), r.Next(33), r.Next(2) == 1,
            r.Next(2) == 1, r.Next(-1, 2));
    }
    private static KitPick[] NewPicks(Random random) =>
        new[] { new KitPick((byte)random.Next(256), (byte)random.Next(256)), new KitPick((byte)random.Next(256), (byte)random.Next(256)) };

    private static MatchKits NewKits(Random random)
    {
        Kit NewKit()
        {
            Kit kit = Kit.Original;
            for (int role = 0; role < Kit.Roles; role++)
            {
                int kind = random.Next(3);
                if (kind == 1) kit = kit.With((KitRole)role, KitColour.Nes((byte)random.Next(0x40)));
                if (kind == 2) kit = kit.With((KitRole)role, KitColour.Rgb((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)));
            }
            return kit;
        }
        string Name() => new string(Enumerable.Range(0, random.Next(17)).Select(_ => "abcxyz019-"[random.Next(10)]).ToArray());
        return new MatchKits(NewKit(), NewKit(), NewKit(), NewKit(), Name(), Name());
    }

    /// <summary>E30.b: an extension tail of up to 3 fields with ids from <paramref name="firstId"/> (half the time empty).</summary>
    private static MessageTail NewTail(Random random, int firstId = 1, int maxLength = 40)
    {
        if (random.Next(2) == 0) return MessageTail.Empty;
        var ids = Enumerable.Range(firstId, 256 - firstId).OrderBy(_ => random.Next()).Take(random.Next(1, 4));
        return new MessageTail(ids.Select(id => new KeyValuePair<byte, byte[]>((byte)id, Bytes(random, random.Next(maxLength + 1)))));
    }

    private static Command NewCommand(Random random) =>
        new((CommandId)random.Next(1, 6), Bytes(random, random.Next(Command.MaxArgs + 1)));

    private static readonly Dictionary<MessageType, Func<Random, Message>> Generators = new()
    {
        [MessageType.Hello] = r => new Hello((ushort)r.Next(65536), Text(r), Text(r),
            r.Next(2) == 0 ? null : (ushort)r.Next(65536), r.Next(3) == 0 ? null : (HelloRole)r.Next(2), r.Next(2) == 0 ? null : Text(r),
            NewTail(r, 4)),                                                                       // E30.b: the tail
        [MessageType.Challenge] = r => new Challenge(Bytes(r, 16), (uint)r.Next(), NewTail(r)),
        [MessageType.Auth] = r => new Auth(Bytes(r, 16), Bytes(r, 32), NewTail(r)),
        [MessageType.Welcome] = r => new Welcome(r.Next(1, Welcome.MaxPlayerId + 1), Bytes(r, 32), Bytes(r, 16), NewTail(r)),
        [MessageType.Reject] = r => new Reject((CloseReason)r.Next(1, 12), Text(r), NewTail(r)),
        [MessageType.UpdateOffer] = r => new UpdateOffer(Text(r), (ushort)r.Next(65536), (ushort)r.Next(65536),
            Enumerable.Range(0, r.Next(UpdateOffer.MaxPackages + 1)).Select(_ => new PackageOffer(Text(r), Version(r), Text(r),
                (ulong)r.NextInt64(), Bytes(r, 32))).ToArray(), r.Next(2) == 1, NewTail(r)),
        [MessageType.UpdateChoice] = r => new UpdateChoice(r.Next(256), NewTail(r)),
        [MessageType.PackageRequest] = r => new PackageRequest(r.Next(8), r.Next(65536), (uint)r.NextInt64(1L << 32), NewTail(r)),
        [MessageType.PackageChunk] = r => new PackageChunk(r.Next(8), r.Next(65536), (uint)r.NextInt64(1L << 32),
            Bytes(r, r.Next(PackageChunk.MaxData + 1)), NewTail(r)),
        [MessageType.RoomInfo] = r => new RoomInfo((ushort)r.Next(65536), NewTail(r, 1, 600)),
        [MessageType.LobbyState] = r => new LobbyState((ushort)r.Next(65536),
            Enumerable.Range(0, 12).Select(_ => new LobbySlot(r.Next(33), r.Next(4))).ToArray(), r.Next(33), Bytes(r, 32),
            Config(r), new Series((uint)r.Next(), r.Next(2) == 1), (LobbyPhase)r.Next(5), Text(r), NewKits(r), NewPicks(r), r.Next(2) == 1,
            NewDraft(r)),
        [MessageType.LobbyRequest] = r => new LobbyRequest((LobbyAction)r.Next(1, 13), r.Next(65), r.Next(65)),
        [MessageType.PeerInfo] = r => new PeerInfo(Bytes(r, 32), Text(r)),
        [MessageType.MenuEdit] = r => new MenuEdit((MenuEditKind)r.Next(1, 8), (ushort)r.Next(65536), Bytes(r, r.Next(256))),
        [MessageType.Start] = r => new Start(Config(r), new Series((uint)r.Next()), (ushort)r.Next(65536),
            (ulong)r.NextInt64(), (uint)r.Next(), NewKits(r), NewPicks(r)),
        [MessageType.Players] = r => new Players(Enumerable.Range(1, Welcome.MaxPlayerId).Where(_ => r.Next(3) == 0)
            .Select(id => new PlayerEntry(id, Text(r), r.Next(PlayerEntry.MaxFlags + 1))).ToArray()),
        [MessageType.Input] = r => new Input(r.Next(1, 13), r.Next(1 << 20), Bytes(r, r.Next(1, 17)), r.Next(-1, 1 << 20)),
        [MessageType.Confirmed] = r => new Confirmed(r.Next(1 << 20),
            Enumerable.Range(0, r.Next(1, 9)).Select(_ => new ConfirmedStep(Bytes(r, 12),
                Enumerable.Range(0, r.Next(4) == 0 ? r.Next(1, 4) : 0).Select(_ => NewCommand(r)).ToArray())).ToArray(),
            r.Next(2) == 0 ? null : new StepHash(r.Next(1 << 20), (ulong)r.NextInt64())),
        [MessageType.Ping] = r => new Ping((uint)r.Next(), (uint)r.Next(), r.Next(int.MinValue, int.MaxValue)),
        [MessageType.CommandRequest] = r => new CommandRequest(NewCommand(r)),
        [MessageType.PlayerPings] = r => new PlayerPings((uint)r.Next(),
            Enumerable.Range(0, r.Next(Welcome.MaxPlayerId + 1)).Select(_ => (ushort)r.Next(10002)).ToArray()),
        [MessageType.ResyncRequest] = r => new ResyncRequest(r.Next(), (ResyncReason)r.Next(2)),
        [MessageType.State] = r => new State(r.Next(), Bytes(r, r.Next(2) == 0 ? ClassicMatch.SnapshotSize : ClassicMatch.ExtendedSnapshotSize)),
        [MessageType.Leave] = r => new Leave((CloseReason)r.Next(12), NewTail(r)),
        [MessageType.Invite] = r => new InviteMessage(InviteAction.Issue, r.Next(1, 1441), r.Next(65), r.Next(2) == 1),
        [MessageType.RoomChat] = r => new RoomChat("Привет " + Text(r), Text(r)),
        [MessageType.LockerPreview] = r => new LockerPreview(LockerPage.Tactics, Bytes(r, 20)),
        [MessageType.ServerNotice] = r => new ServerNotice((NoticeKind)r.Next(4), r.Next(ushort.MaxValue + 1), r.Next(3) == 0 ? "" : Text(r) + Text(r), NewTail(r)),   // E29.i
        [MessageType.Reconnect] = r => new Reconnect(Bytes(r, 16), r.Next(-1, 1 << 20)),
        [MessageType.ModList] = r => new ModList(Enumerable.Range(0, r.Next(4)).Select(i => new ModOffer($"mod-{i}", Version(r),
            Enumerable.Range(0, r.Next(1, 5)).Select(k => new ModFile(k == 0 ? "manifest.json" : $"teams/t{k}.team.json", r.Next(ModFile.MaxSize + 1),
                Bytes(r, 32))).ToList())).ToList()),                                       // E7.w
        [MessageType.ModRequest] = r => new ModRequest(r.Next(16), r.Next(255), r.Next(ModFile.MaxSize + 1)),
        [MessageType.ModChunk] = r => new ModChunk(r.Next(16), r.Next(255), r.Next(ModFile.MaxSize + 1), Bytes(r, r.Next(ModChunk.MaxData + 1))),
        [MessageType.ReportChunk] = r => new ReportChunk(0, 4096, Bytes(r, r.Next(1, ReportChunk.MaxData + 1))),
    };

    public static IEnumerable<object[]> Types() => Enum.GetValues<MessageType>().Select(t => new object[] { t });

    [Theory]
    [MemberData(nameof(Types))]
    public void EveryMessageRoundTrips(MessageType type)
    {
        var random = new Random(1000 + (int)type);
        int iterations = type == MessageType.State ? 100 : 1000;            // random snapshots deflate slowly
        for (int i = 0; i < iterations; i++)
        {
            Message message = Generators[type](random);
            Assert.Equal(type, message.Type);
            byte[] bytes = MessageCodec.ToBytes(message);
            Message read = MessageCodec.Read(bytes);
            Assert.Equal(type, read.Type);
            Assert.Equal(bytes, MessageCodec.ToBytes(read));
        }
    }

    [Fact]
    public void FieldsSurviveTheRoundTrip()
    {
        var hello = (Hello)MessageCodec.Read(MessageCodec.ToBytes(new Hello(1, "0.9.0", "Кунио")));
        Assert.Equal((1, "0.9.0", "Кунио"), (hello.Protocol, hello.GameVersion, hello.PlayerName));

        var config = new MatchConfig(humans0: 2, team0: 5, team1: 9, viewRule: ClassicViewRule.Fill);
        var series = new Series(77);
        byte[] hash = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();
        var slots = Enumerable.Range(0, 12).Select(i => new LobbySlot(i == 2 ? 7 : 0, i == 2 ? 3 : 0)).ToArray();
        var lobby = (LobbyState)MessageCodec.Read(MessageCodec.ToBytes(
            new LobbyState(513, slots, 7, hash, config, series, LobbyPhase.Tactics, "room")));
        Assert.Equal(513, lobby.Revision);
        Assert.Equal(7, lobby.Slots[2].PlayerId);
        Assert.True(lobby.Slots[2].Ready && lobby.Slots[2].Captain);
        Assert.Equal(0, lobby.Slots[3].PlayerId);
        Assert.Equal(hash, lobby.GameplayHash.ToArray());
        Assert.Equal(config.ToBytes(), lobby.Config.ToBytes());
        Assert.Equal(series.ToBytes(), lobby.Series.ToBytes());
        Assert.Equal((LobbyPhase.Tactics, "room"), (lobby.Phase, lobby.RoomName));
        Assert.Equal(MatchKits.Original.ToBytes(), lobby.Kits.ToBytes());                         // no kits given: the defaults
        Assert.Equal((KitPick.Default(0), KitPick.Default(1), false), (lobby.Pick(0), lobby.Pick(1), lobby.KitClash));
        var picked = (LobbyState)MessageCodec.Read(MessageCodec.ToBytes(new LobbyState(1, slots, 7, hash, config, series, LobbyPhase.TeamSelect,
            "room", null, new[] { new KitPick(0x5B, 0x11), new KitPick(0x0B, 0x22) }, true)));   // E20.k
        Assert.Equal((new KitPick(0x5B, 0x11), new KitPick(0x0B, 0x22), true), (picked.Pick(0), picked.Pick(1), picked.KitClash));

        // E7.m: the mod teams and the team count; Start's mod teams.
        var mods = (LobbyState)MessageCodec.Read(MessageCodec.ToBytes(new LobbyState(3, slots, 7, hash, config, series, LobbyPhase.TeamSelect, "room")
            { ModTeams = new[] { 14, -1 }, TeamCount = 20 }));
        Assert.Equal(new[] { 14, -1 }, mods.ModTeams);
        Assert.Equal(new[] { -1, -1 }, lobby.ModTeams);
        Assert.Equal((20, 14), (mods.TeamCount, lobby.TeamCount));
        byte[] bad = MessageCodec.ToBytes(new LobbyState(3, slots, 7, hash, config, series, LobbyPhase.TeamSelect, "room") { ModTeams = new[] { 30, -1 }, TeamCount = 20 });
        Assert.ThrowsAny<FormatException>(() => MessageCodec.Read(bad));
        var started = (Start)MessageCodec.Read(MessageCodec.ToBytes(new Start(config, series, 9, 0x1234, 77) { ModTeams = new[] { -1, 31 } }));
        Assert.Equal(new[] { -1, 31 }, started.ModTeams);
        Assert.Equal(((ushort)9, 0x1234UL, 77U), (started.Seed, started.StartStateHash, started.StepZeroTimeMs));

        // E24: the draft block.
        var at = new int[2, 6];
        at[0, 0] = 7; at[0, 5] = 9; at[1, 0] = 8;
        var drafted = (LobbyState)MessageCodec.Read(MessageCodec.ToBytes(new LobbyState(2, slots, 7, hash, config, series, LobbyPhase.Room,
            "room", draft: new LobbyDraft(new[] { 12, 3 }, at, 7, 8, 1, 2, 0, 3, 0, true, false, 1))));
        LobbyDraft d = drafted.Draft;
        Assert.Equal(new byte[] { 12, 3 }, d.List.ToArray());
        Assert.Equal((7, 9, 8, 0), (d.At(0, 0), d.At(0, 5), d.At(1, 0), d.At(1, 1)));
        Assert.Equal((7, 8, 1, 2, 0, 3, 0), (d.Captain(0), d.Captain(1), d.Turn, d.Owed(0), d.Owed(1), d.Selected(0), d.Selected(1)));
        Assert.Equal((true, false, 1), (d.Ready(0), d.Ready(1), d.ResetAskedBy));
        Assert.Equal((0, 5), d.Place(9));
        Assert.Equal((-1, -1), d.Place(12));

        var kits = new MatchKits(Kit.Original.With(KitRole.Shirt, KitColour.Rgb(200, 10, 20)), Kit.Original, Kit.Original,
            Kit.Original.With(KitRole.Socks, KitColour.Nes(0x16)), "away", "");
        var start = (Start)MessageCodec.Read(MessageCodec.ToBytes(new Start(config, series, 9, 0x1234, 77, kits,
            new[] { new KitPick(0x5B, 0x11), new KitPick(0x3A, 0x3A) })));
        Assert.Equal(kits.ToBytes(), start.Kits.ToBytes());
        Assert.Equal((new KitPick(0x5B, 0x11), new KitPick(0x3A, 0x3A)), (start.Pick(0), start.Pick(1)));
        Assert.Equal(("away", KitColour.Rgb(200, 10, 20), KitColour.Nes(0x16)),
            (start.Kits.Name(0), start.Kits.For(0, false)[KitRole.Shirt], start.Kits.For(1, true)[KitRole.Socks]));
        Assert.Equal((9, 0x1234UL, 77U), (start.Seed, start.StartStateHash, start.StepZeroTimeMs));

        var confirmed = (Confirmed)MessageCodec.Read(MessageCodec.ToBytes(new Confirmed(40,
            new[] { new ConfirmedStep(new byte[12]), new ConfirmedStep(Enumerable.Repeat((byte)0x81, 12).ToArray(),
                new[] { new Command(CommandId.SetController, new byte[] { 3, 0 }) }) },
            new StepHash(40, 0x0123456789ABCDEF))));
        Assert.Equal(40, confirmed.FirstStep);
        Assert.Equal(2, confirmed.Steps.Count);
        Assert.Empty(confirmed.Steps[0].Commands);
        Assert.Equal(0x81, confirmed.Steps[1].Inputs[11]);
        Assert.Equal(CommandId.SetController, confirmed.Steps[1].Commands[0].Id);
        Assert.Equal(new byte[] { 3, 0 }, confirmed.Steps[1].Commands[0].Args.ToArray());
        Assert.Equal((40, 0x0123456789ABCDEFUL), (confirmed.Hash!.Value.Step, confirmed.Hash.Value.Hash));
    }

    [Fact]
    public void LayoutIsLittleEndianAsSpecified()
    {
        Assert.Equal(new byte[] { 0x20, 3, 0x04, 0x03, 0x02, 0x01, 2, 0xAA, 0xBB, 0xFF, 0xFF, 0xFF, 0xFF },
            MessageCodec.ToBytes(new Input(3, 0x01020304, new byte[] { 0xAA, 0xBB }, -1)));
        Assert.Equal(new byte[] { 0x22, 1, 0, 0, 0, 2, 0, 0, 0, 0xFE, 0xFF, 0xFF, 0xFF }, MessageCodec.ToBytes(new Ping(1, 2, -2)));

        byte[] confirmed = MessageCodec.ToBytes(new Confirmed(0x10, new[]
            { new ConfirmedStep(Enumerable.Range(1, 12).Select(i => (byte)i).ToArray(), new[] { new Command(CommandId.EndBreak, new byte[] { 9 }) }) },
            new StepHash(0x10, 0x8877665544332211)));
        Assert.Equal(new byte[] { 0x21, 0x10, 0, 0, 0, 1, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 1, 2, 1, 9, 1, 0x10, 0, 0, 0,
            0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77, 0x88 }, confirmed);
    }

    [Fact]
    public void SizesMatchTheSpec()
    {
        var random = new Random(5);
        int Size(Message m) => MessageCodec.ToBytes(m).Length;

        Assert.Equal(21, Size(new Challenge(new byte[16], 7)));
        Assert.Equal(49, Size(new Auth(new byte[16], new byte[32])));
        Assert.Equal(50, Size(new Welcome(1, new byte[32], new byte[16])));
        Assert.Equal(4, Size(new LobbyRequest(LobbyAction.Ready, 1, 1)));
        Assert.Equal(13, Size(new Ping(0, 0, 0)));
        Assert.Equal(6, Size(new ResyncRequest(0)));
        Assert.Equal(2, Size(new Leave(CloseReason.Quit)));
        Assert.Equal(21, Size(new Reconnect(new byte[16], -1)));
        Assert.Equal(5, Size(new ServerNotice(NoticeKind.Shutdown, 60, "")));
        Assert.Equal(133, Size(new ServerNotice(NoticeKind.Info, 0, new string('n', ServerNotice.MaxTextBytes))));
        Assert.Equal(1 + MatchConfig.Size + Series.Size + 130 + 4 + 2 + 8 + 4 + 2, Size(new Start(new MatchConfig(), new Series(1), 0, 0, 0)));
        Assert.Equal(223, 1 + MatchConfig.Size + Series.Size + 130 + 4 + 2 + 8 + 4 + 2);        // E20.e: + 130..162 bytes of kits, E20.k: + 4 of picks, E7.m: + 2 mod teams, E32.f: + 1 skill rule, E38.a: + 1 simulation FPS, E22.af: + 1 target, E44.c: + 2 replay timing
        for (int n = 1; n <= Input.MaxPads; n++) Assert.Equal(11 + n, Size(new Input(1, 0, new byte[n], -1)));
        for (int n = 1; n <= Confirmed.MaxSteps; n++)
        {
            ConfirmedStep[] steps = Enumerable.Range(0, n).Select(_ => new ConfirmedStep(new byte[12])).ToArray();
            Assert.Equal(7 + 13 * n, Size(new Confirmed(0, steps)));
            Assert.Equal(7 + 13 * n + 12, Size(new Confirmed(0, steps, new StepHash(0, 0))));
        }

        // Upper bounds with the longest strings and payloads.
        string longest = new('x', 32);
        Assert.Equal(69, Size(new Hello(1, longest, longest)));
        Assert.Equal(35, Size(new Reject(CloseReason.Full, longest)));
        Assert.Equal(66, Size(new PeerInfo(new byte[32], longest)));
        Assert.Equal(260, Size(new MenuEdit(MenuEditKind.Lineup, 0, new byte[MenuEdit.MaxPayload])));
        Assert.Equal(64, Size(new CommandRequest(new Command(CommandId.SwapPositions, new byte[Command.MaxArgs]))));
        string longName = new('k', MatchKits.MaxNameLength);
        var longestKits = new MatchKits(Kit.Original, Kit.Original, Kit.Original, Kit.Original, longName, longName);
        Assert.Equal(162, longestKits.ByteCount);
        Assert.Equal(171 + 162 + 21 + 3 + 2 + 1, Size(new LobbyState(0, new LobbySlot[12], 0, new byte[32], new MatchConfig(), new Series(1), LobbyPhase.Room, longest, longestKits)));
        Assert.Equal(223 + 32, Size(new Start(new MatchConfig(), new Series(1), 0, 0, 0, longestKits)));
        _output.WriteLine($"Start 223..255, LobbyState ≤ 390 (draft 21..53, E7.m mod teams 3; MatchConfig {MatchConfig.Size}, Series {Series.Size}, kits 130..162)");

        Assert.Equal(Generators.Count, Enum.GetValues<MessageType>().Length);
        var unreliable = new[] { MessageType.Input, MessageType.Confirmed, MessageType.Ping, MessageType.PlayerPings };
        var bulk = new[] { MessageType.PackageRequest, MessageType.PackageChunk };            // E30.g
        foreach (var (type, generate) in Generators)
            Assert.Equal(unreliable.Contains(type) ? 1 : bulk.Contains(type) ? 2 : 0, generate(random).Channel);
    }

    [Theory]
    [MemberData(nameof(Types))]
    public void MalformedIsRejected(MessageType type)
    {
        var random = new Random(2000 + (int)type);
        for (int i = 0; i < 20; i++)
        {
            byte[] bytes = MessageCodec.ToBytes(Generators[type](random));
            for (int length = 0; length < bytes.Length; length++)
            {
                byte[] cut = bytes.AsSpan(0, length).ToArray();
                if (!typeof(FrozenMessage).IsAssignableFrom(Generators[type](new Random(0)).GetType()))
                {
                    Assert.Throws<FormatException>(() => MessageCodec.Read(cut));
                    continue;
                }

                // E30.b: a frozen message cut at a tail field boundary is a valid message with fewer fields: it must round-trip.
                Message? read = null;
                try { read = MessageCodec.Read(cut); }
                catch (FormatException) { }
                if (read != null) Assert.Equal(cut, MessageCodec.ToBytes(read));
            }
            Assert.Throws<FormatException>(() => MessageCodec.Read(bytes.Concat(new byte[] { 0 }).ToArray()));
        }
    }

    [Fact]
    public void FieldsOutOfRangeAreRejected()
    {
        var known = Enum.GetValues<MessageType>().Select(t => (int)t).ToHashSet();
        for (int t = 0; t < 256; t++)
            if (!known.Contains(t)) Assert.Throws<FormatException>(() => MessageCodec.Read(new[] { (byte)t, (byte)0, (byte)0, (byte)0, (byte)0 }));

        // Players: 65 entries (E30.b: 64), ids not ascending, player 0, unknown flags.
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x15, 65 }.Concat(Enumerable.Range(1, 65)
            .SelectMany(i => new byte[] { (byte)i, 0, 0 })).ToArray()));
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x15, 2, 5, 0, 0, 5, 0, 0 }));
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x15, 1, 0, 0, 0 }));

        // E29.i: notice kind 4, text over 128 bytes, bad UTF-8; reason 12.
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x42, 4, 0, 0, 0 }));
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x42, 0, 0, 0, 129 }.Concat(new byte[129]).ToArray()));
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x42, 0, 0, 0, 1, 0xFF }));
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x40, 12 }));
        Assert.Throws<ArgumentException>(() => new ServerNotice(NoticeKind.Info, 0, new string('я', 65)));
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x15, 1, 3, 32, 0 }));          // E30.b: bit 4 is the spectator
        var players = (Players)MessageCodec.Read(new byte[] { 0x15, 2, 3, 1, 1, 0x41, 9, 0, 0 });
        Assert.Equal(new[] { (3, "A", true), (9, "", false) }, players.Entries.Select(e => ((int)e.PlayerId, e.Name, e.Matches)).ToArray());
        Assert.Equal(3, ((Players)MessageCodec.Read(new byte[] { 0x15, 1, 3, 7, 0 })).Entries[0].Health);      // E5.p: bits 1-2
        Assert.True(((Players)MessageCodec.Read(new byte[] { 0x15, 1, 3, 8, 0 })).Entries[0].Waiting);         // E5.k: bit 3

        // Input count 0 and 17, human 0 and 13.
        byte[] input = MessageCodec.ToBytes(new Input(1, 0, new byte[1], -1));
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(input, 6, 0)));
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x20, 1, 0, 0, 0, 0, 17 }.Concat(new byte[17 + 4]).ToArray()));
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(input, 1, 0)));
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(input, 1, 13)));

        // Confirmed count 0 and 9, has-hash 2.
        byte[] confirmed = MessageCodec.ToBytes(new Confirmed(0, new[] { new ConfirmedStep(new byte[12]) }));
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(confirmed, 5, 0)));
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x21, 0, 0, 0, 0, 9 }.Concat(new byte[9 * 13 + 1]).ToArray()));
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(confirmed, confirmed.Length - 1, 2)));

        // Reasons, actions, kinds, commands, phases out of range.
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x05, 0, 0 }));
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x05, 12, 0 }));
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x40, 12 }));
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x11, 13, 1, 1 }));         // E24: actions 1-10 (E30.b: 1-12)
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x11, 1, 65, 1 }));
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x13, 8, 0, 0, 0 }));                                       // menu edit 8 (7 = Music, E25.s)
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x23, 7, 0 }));                     // command 7 (6 = Music, E25.s)
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x23, 1, 62 }.Concat(new byte[62]).ToArray()));
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x04, 0 }.Concat(new byte[48]).ToArray()));
        byte[] lobby = MessageCodec.ToBytes(new LobbyState(0, new LobbySlot[12], 0, new byte[32], new MatchConfig(), new Series(1), LobbyPhase.Room, ""));
        const int draft = 21 + 3 + 2;                                                                      // E24: an empty draft, E7.m: then 3 bytes of mod teams, E25.s: 2 tunes
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(lobby, lobby.Length - 2 - draft, 5)));      // phase
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(lobby, 4, 4)));                     // slot flags
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(lobby, 28 + 32, 1)));                // config version
        int kitsAt = 1 + 2 + 24 + 1 + 32 + MatchConfig.Size + Series.Size;                                 // E20.e
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(lobby, kitsAt, 3)));                 // colour kind 3
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(lobby, kitsAt + 2, 1)));             // default padding
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(lobby, kitsAt + MatchKits.ColourBytes, 17)));   // name length
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(lobby, lobby.Length - 3 - draft, 2)));      // restart outside Match
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(lobby, lobby.Length - 3 - draft, 8)));      // unknown lobby flag
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(lobby, lobby.Length - 11, 2)));      // E24: turn 2
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(lobby, lobby.Length - 6, 3 << 2)));  // E24: reset by side 2
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(lobby, lobby.Length - draft, 33)));  // E24: list too long
        Assert.Throws<FormatException>(() => MessageCodec.Read(Patched(lobby, lobby.Length - 1, 0x80)));  // E25.s: tune 128

        // Strings: longer than 32 bytes, invalid UTF-8.
        Assert.Throws<ArgumentException>(() => new Hello(1, new string('я', 17), ""));
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x05, 1, 33 }.Concat(new byte[33]).ToArray()));
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x05, 1, 2, 0xC3, 0x28 }));

        // Snapshots: bad deflate, wrong inflated length.
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x31, 0, 0, 0, 0, 3, 0, 0xFF, 0xFF, 0xFF }));
        byte[] state = MessageCodec.ToBytes(new State(0, new byte[ClassicMatch.SnapshotSize]));
        byte[] shortDeflate = Deflate(new byte[ClassicMatch.SnapshotSize - 1]);
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x31, 0, 0, 0, 0, (byte)shortDeflate.Length, (byte)(shortDeflate.Length >> 8) }
            .Concat(shortDeflate).ToArray()));
        byte[] bomb = Deflate(new byte[1 << 20]);
        Assert.Throws<FormatException>(() => MessageCodec.Read(new byte[] { 0x31, 0, 0, 0, 0, (byte)bomb.Length, (byte)(bomb.Length >> 8) }
            .Concat(bomb).ToArray()));
        Assert.IsType<State>(MessageCodec.Read(state));
    }

    private static byte[] Patched(byte[] bytes, int at, byte value)
    {
        byte[] copy = (byte[])bytes.Clone();
        copy[at] = value;
        return copy;
    }

    private static byte[] Deflate(byte[] raw)
    {
        using var output = new MemoryStream();
        using (var deflate = new System.IO.Compression.DeflateStream(output, System.IO.Compression.CompressionLevel.Optimal, true))
            deflate.Write(raw);
        return output.ToArray();
    }

    /// <summary>A match state after a minute and a half of play compresses to at most 1200 bytes on the wire.</summary>
    [SkippableFact]
    public void StateCompresses()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(team0: 0, team1: 3);
        var match = new ClassicMatch(rom, MatchStarter.Start(config, rom, 0x2468).Ram) { Rules = new MatchRules(config, false) };
        var random = new Random(9);
        int worst = 0;
        for (int step = 1; step <= 1800; step++)
        {
            byte pad = (byte)(random.Next(8) == 0 ? 0x80 : 1 << random.Next(4));
            match.Step(new byte[] { pad, (byte)random.Next(256), 0, 0 });
            if (step % 300 != 0) continue;
            byte[] wire = MessageCodec.ToBytes(new State(step, match.SaveState()));
            worst = Math.Max(worst, wire.Length);
            _output.WriteLine($"step {step}: snapshot {ClassicMatch.SnapshotSize} B -> message {wire.Length} B");
        }

        Assert.InRange(worst, 1, 1200);
    }
}
