using System;
using System.Buffers;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Kunio.Client.Input;
using Kunio.Client.Ui.Screens;
using Kunio.Client.Video;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Boot;

/// <summary>One offline challenge or checkpoint. Only a live challenge reserves P1 for the local pad.</summary>
internal sealed class CoachMatch
{
    private readonly CoachTeam? _home, _away;
    private Capture? _capture;
    internal Recording? Replay { get; }
    internal bool Autoplay { get; }
    internal string Title { get; }
    internal string KickoffHint { get; }

    private CoachMatch(MatchConfig config, TeamRecord[] records, Strings text, bool autoplay, Recording? replay)
    {
        Replay = replay;
        Autoplay = autoplay;
        string home = TeamChoice.Name(text, config, 0), away = TeamChoice.Name(text, config, 1);
        if (replay == null)
        {
            _home = new CoachTeam(0, records[0], config.Team(0), config.Lineup(0));
            _away = new CoachTeam(1, records[1], config.Team(1), config.Lineup(1));
            _home.Scout(records[1], config.Team(1), config.Lineup(1));
            _away.Scout(records[0], config.Team(0), config.Lineup(0));
            Title = $"{home} (P1) — {away}";
            KickoffHint = text.Language == "ru" ? "Вы играете за P1. Нажмите A или B для розыгрыша." : "You control P1. Press A or B to kick off.";
        }
        else
        {
            Title = (text.Language == "ru" ? "Просмотр" : "Replay") + $" · {home} — {away}";
            if (config.Surface == FieldSurface.Grass) Title += $" · {text["weather.grass"]} · {text["weather.downpour"]}";
            if (config.Surface == FieldSurface.Sand) Title += $" · {text["weather.sand"]} · {text["weather.storm"]}";
            KickoffHint = "";
        }
    }

    private static MatchConfig Rules(int home, int away, TeamLineup? left = null, TeamLineup? right = null, int cpu = -1,
        MatchConfig? forecast = null, bool sameTeamControl = false, bool hardRestarts = false) =>
        new(cpu == 0 ? 0 : 6, cpu == 1 ? 0 : 6, team0: home, team1: away, lineup0: cpu == 0 ? null : left,
            lineup1: cpu == 1 ? null : right, halfSeconds: 120, overtime: false, penalties: false,
            surface: forecast?.Surface ?? FieldSurface.Ground, humidity: forecast?.Humidity ?? 0,
            rain: forecast?.Rain ?? 0, wind: forecast?.Wind ?? 0, allowSameTeam: sameTeamControl,
            botSpeed: cpu >= 0 || hardRestarts ? BotSpeed.Hard : BotSpeed.Normal, viewRule: ClassicViewRule.Wide, goalReplays: false);

    private static MatchConfig Challenge(ClassicPrgRom rom)
    {
        int Strength(int team) => CoachLineup.Strength(TeamRecord.FromClassic(rom, Teams.EngineTeam(team)), team);
        int home = Strength(Teams.Japan1);
        int opponent = Enumerable.Range(1, MatchConfig.TeamCount - 1).MinBy(team => Math.Abs(Strength(team) - home));
        var config = Rules(Teams.Japan1, opponent);
        TeamRecord[] teams = MatchStarter.Records(config, rom);
        return MatchConfigs.With(config, lineup0: CoachLineup.Pick(teams[0], config.Team(0), 0, 0, true),
            lineup1: CoachLineup.Pick(teams[1], config.Team(1), 1, 0, true));
    }

    internal static void Start(Strings text, bool autoplay, string? replayPath, string? recordPath)
    {
        if (recordPath != null)
        {
            if (replayPath != null || !recordPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("Use --coach --coach-record <new.json> to record a challenge.");
            recordPath = Path.GetFullPath(recordPath);
            if (!Directory.Exists(Path.GetDirectoryName(recordPath)) || File.Exists(recordPath) || Directory.Exists(recordPath))
                throw new IOException("Choose a new JSON file in an existing folder.");
        }
        ClassicPrgRom rom = KunioSession.Prg!;
        var replay = replayPath == null ? null : Recording.Read(replayPath);
        MatchConfig config = replay?.First ?? Challenge(rom);
        ushort seed = replay?.Seed ?? (autoplay ? (ushort)1 : (ushort)Random.Shared.Next(1, ushort.MaxValue + 1));
        MatchStart start = MatchStarter.Start(config, rom, seed);
        if (KunioSession.SpriteImage is { } image)
        {
            var picks = MatchKitChoice.PicksFor(config, image, seed);
            if (MatchKitChoice.Clash(config))
                MatchKitChoice.Picks[1] = (config.Team(1), KitPick.RandomAgainst(image, picks[0], seed));
        }
        WeatherView.Use(config, start);
        KunioSession.VersusState = null;
        KunioSession.Coach = new CoachMatch(config, start.Teams, text, autoplay, replay);
        if (recordPath != null) KunioSession.Coach._capture = new Capture(recordPath, config, seed);
        GD.Print($"KUNIO COACH start {KunioSession.Coach.Title} teams={config.Team(0)}/{config.Team(1)} seed={seed} autoplay={autoplay}");
        if (replay != null) GD.Print($"KUNIO COACH replay expectedSteps={replay.Steps} recordedHash={replay.FinalHash} " +
            $"surface={config.Surface} humidity={config.Humidity} rain={config.Rain} wind={config.Wind}");
    }

    internal void Play(PpuFrameSource match, Span<byte> inputs, byte local)
    {
        if (Replay is { } replay)
        {
            if (match.Steps >= replay.Steps)
                throw new InvalidDataException($"KUNIO COACH replay exhausted at {match.Steps} steps before full time.");
            replay.Pads.AsSpan((int)match.Steps * HumanControl.Humans, HumanControl.Humans).CopyTo(inputs);
            return;
        }
        inputs.Clear();
        if (!match.Paused)
        {
            ReadOnlySpan<byte> ram = match.Ram;
            _home!.Play(ram, match.Humans!, inputs);
            _away!.Play(ram, match.Humans!, inputs);
        }
        inputs[0] = local;
        // Every call immediately precedes a logic step, including Start and the resume countdown.
        _capture?.Append(inputs);
    }

    private sealed record Capture(string Path, MatchConfig First, ushort Seed)
    {
        internal const int Limit = 360000 * HumanControl.Humans; // Five hours at the challenge's 20 Hz, including pauses.
        internal ArrayBufferWriter<byte> Pads { get; } = new();
        internal void Append(ReadOnlySpan<byte> inputs)
        {
            if (Pads.WrittenCount >= Limit) throw new InvalidDataException("Challenge exceeds the recording limit.");
            Pads.Write(inputs);
        }
    }

    internal void SaveChallenge(PpuFrameSource match, MatchConfig second)
    {
        if (_capture is not { } capture) return;
        var first = capture.First;
        var pads = capture.Pads.WrittenSpan;
        if (pads.Length != match.Steps * HumanControl.Humans)
            throw new InvalidDataException("Incomplete challenge input stream.");

        // Produce the same simulation-only hash as Fixture.SaveAndVerify, without renderer state.
        var rom = KunioSession.Prg!;
        var check = MatchStarter.Start(first, rom, capture.Seed).Match(rom, new MatchRules(first, holdsBreaks: true));
        check.ViewRule = first.ViewRule;
        for (int i = 0; i < pads.Length; i += HumanControl.Humans)
        {
            if (check.Over) throw new InvalidDataException("Recorded challenge ended early.");
            if (check.HalfBreak)
                check.EndBreak(ram =>
                {
                    for (int side = 0; side < 2; side++)
                        MatchRules.WriteLineup(ram, side, second.Lineup(side), Teams.FirstCharacter(first.Team(side)));
                });
            check.Step(pads.Slice(i, HumanControl.Humans));
        }
        var replay = new ClassicScoreboard(check.Ram);
        var live = match.ReadState();
        if (!check.Over || replay.LeftBcd != live.LeftBcd || replay.RightBcd != live.RightBcd)
            throw new InvalidDataException("Recorded challenge failed the final score check.");
        string hash = check.Hash().ToString("X16");
        var payload = new Recording.Payload(first.ToBytes(), capture.Seed, second.ToBytes(), pads.ToArray(), hash, true, Autoplay);
        using (var file = new FileStream(capture.Path, FileMode.CreateNew, System.IO.FileAccess.Write, FileShare.None))
            JsonSerializer.Serialize(file, payload);
        GD.Print($"KUNIO COACH recorded steps={match.Steps} hash={hash} path={capture.Path}");
    }

    internal void EndBreak(PpuFrameSource match, MatchConfig config)
    {
        ReadOnlySpan<byte> snapshot = match.Ram;
        TeamLineup home = Replay?.Second.Lineup(0) ?? _home!.Break(snapshot);
        TeamLineup away = Replay?.Second.Lineup(1) ?? _away!.Break(snapshot);
        _home?.UpdateOpposition(away);
        _away?.UpdateOpposition(home);
        var score = new ClassicMatchState(snapshot);
        GD.Print($"KUNIO COACH half-time {score.LeftBcd:X}-{score.RightBcd:X} formations={home.Formation}/{away.Formation}");
        match.EndBreak(ram =>
        {
            if (config.Humans(0) != 0) MatchRules.WriteLineup(ram, 0, home, Teams.FirstCharacter(config.Team(0)));
            if (config.Humans(1) != 0) MatchRules.WriteLineup(ram, 1, away, Teams.FirstCharacter(config.Team(1)));
        });
        KunioSession.Config = MatchConfigs.With(config, lineup0: home, lineup1: away);
    }

    /// <summary>A bounded, local stream of player inputs. The match starts from the loaded classic pack, never a saved game state.</summary>
    internal sealed record Recording(MatchConfig First, ushort Seed, MatchConfig Second, byte[] Pads, string FinalHash)
    {
        internal sealed record Payload(byte[] Config, ushort Seed, byte[] Second, byte[] Pads, string FinalHash,
            bool Human = false, bool Autoplay = false);
        private const int MaxInputBytes = (200 * 120 + 10001) * HumanControl.Humans; // Fixture.Play rejects longer matches.
        internal int Steps => Pads.Length / HumanControl.Humans;

        internal static Recording Read(string path)
        {
            if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("Expected a .json checkpoint after --coach-replay.");
            using var file = File.OpenRead(path);
            if (file.Length is <= 0 or > 8388608) throw new FormatException("Invalid checkpoint size.");
            var data = JsonSerializer.Deserialize<Payload>(file) ?? throw new FormatException("Missing checkpoint.");
            if (data.Seed == 0 || data.FinalHash is not { Length: > 0 and <= 16 } || !data.FinalHash.All(Uri.IsHexDigit))
                throw new FormatException("Invalid checkpoint seed or hash.");
            int limit = data.Human ? Capture.Limit : MaxInputBytes;
            if (data.Pads is not { Length: > 0 } || data.Pads.Length > limit || data.Pads.Length % HumanControl.Humans != 0)
                throw new FormatException("Invalid checkpoint input count.");
            for (int i = 0; i < data.Pads.Length; i++)
            {
                // PadReader passes all eight bits, including simultaneous directions, on P1.
                if (data.Human && i % HumanControl.Humans == 0) continue;
                byte pad = data.Pads[i];
                const int horizontal = PadBits.Left | PadBits.Right, vertical = PadBits.Up | PadBits.Down;
                if ((pad & (PadBits.Start | PadBits.Select)) != 0 || (pad & horizontal) == horizontal || (pad & vertical) == vertical)
                    throw new FormatException("Invalid checkpoint buttons.");
            }

            var first = MatchConfig.Read(data.Config);
            var second = MatchConfig.Read(data.Second);
            // Fixture.Config presets. Use the same initial conditions for both halves:
            // the simulation continues its own weather sequence across the break.
            if ((first.Surface, first.Humidity, first.Rain, first.Wind) is not
                ((FieldSurface.Ground, 0, 0, 0) or (FieldSurface.Grass, 100, 4, 0) or (FieldSurface.Sand, 0, 0, 4)))
                throw new FormatException("Unsupported checkpoint conditions.");
            // Both halves may select their own formation and characters. Rebuild everything else,
            // including all pad numbers and captains, to reject any other mode, team or rule change.
            static TeamLineup FixedPads(TeamLineup lineup, int side)
            {
                var pads = TeamLineup.Default(side, TeamLineup.Positions);
                return new TeamLineup(lineup.Formation, lineup.Characters, pads.Controllers, pads.Captain);
            }
            // A benchmark against Hard has exactly one stock CPU side. It chooses its own formation.
            int cpu = first.Humans(0) == 0 ? 0 : first.Humans(1) == 0 ? 1 : -1;
            if (data.Human && cpu != -1) throw new FormatException("Challenge recordings require twelve pads.");
            // Training.Mirror uses one national team on both ends with twelve recorded pads.
            bool mirror = first.Team(0) == first.Team(1);
            if (mirror && (data.Human || cpu != -1 || first.Surface != FieldSurface.Ground))
                throw new FormatException("Unsupported same-team checkpoint.");
            // The paired corner study uses twelve pads with the Hard restart timing.
            bool hardRestarts = !data.Human && !mirror && cpu == -1 && first.Surface == FieldSurface.Ground &&
                first.BotSpeed == BotSpeed.Hard;
            foreach (var half in new[] { first, second })
            {
                var expected = Rules(first.Team(0), first.Team(1), FixedPads(half.Lineup(0), 0),
                    FixedPads(half.Lineup(1), 1), cpu, first, sameTeamControl: mirror, hardRestarts: hardRestarts);
                if (!expected.ToBytes().SequenceEqual(half.ToBytes())) throw new FormatException("Unsupported checkpoint settings.");
            }
            return new Recording(first, data.Seed, second, data.Pads, data.FinalHash);
        }
    }
}
