using Kunio.Game.Core;
using System;
using System.IO;
using System.Linq;
using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Boot;

internal static class EditorTest
{
    internal static bool Active { get; private set; }

    internal static bool Start(string[] args)
    {
        int i = Array.IndexOf(args, "--editor-test");
        if (i < 0) return false;
        if (i + 4 >= args.Length) throw new IOException("Missing test match arguments");
        var teams = KunioSession.Content!.Teams;
        var home = teams.Find(args[i + 1]) ?? throw new IOException(args[i + 1]);
        var away = teams.Find(args[i + 2]) ?? throw new IOException(args[i + 2]);
        string id = args[i + 3], track = args[i + 4];
        StadiumFile? design = id == "-" ? null : new StadiumLibrary(RomPicker.ModsFolder()).Designs
            .FirstOrDefault(d => d.Id.ToString("N") == id) ?? throw new IOException(id);
        if (track != "-" && !Soundtrack.Library.Tracks.ContainsKey(track)) throw new IOException(track);
        var w = design?.Weather;
        var config = new MatchConfig(1, 0, halfSeconds: 60, overtime: false, penalties: false,
            team0: home.ClassicIndex, team1: away.ClassicIndex, allowSameTeam: true,
            surface: w?.Surface ?? FieldSurface.Ground, rain: w?.Rain ?? 0, wind: w?.Wind ?? 0,
            lightning: w?.Lightning ?? 0, tornado: w?.Tornado ?? 0);
        TeamChoice.Set(config, home.IsClassic ? null : home.StableId, away.IsClassic ? null : away.StableId);
        var start = WeatherView.TryStart(config, out var error) ?? throw new IOException(error);
        WeatherView.Use(config, start);
        KunioSession.VersusState = null;
        StadiumChoice.Choose(design);
        if (track != "-")
        {
            LockerRoomView.Music = 4;
            LockerRoomView.Track = track;
            new ClassicMatchEditor(KunioSession.StartState!).SetFieldTune(LockerRoomView.Music);
        }
        Active = true;
        if (args.Contains("--smoke-editor-match"))
        {
            int at = Array.IndexOf(args, "--smoke-seconds");
            KunioSession.SmokeMatchSeconds = at >= 0 && at + 1 < args.Length &&
                int.TryParse(args[at + 1], out int seconds) && seconds > 0 ? seconds : 3;
            KunioSession.SmokeAutoplay = args.Contains("--smoke-autoplay");
            KunioSession.SmokePerf = args.Contains("--smoke-perf");
        }
        GD.Print($"EDITOR TEST {home.StableId} vs {away.StableId} stadium={id} track={LockerRoomView.TrackForMatch()}");
        return true;
    }
}
