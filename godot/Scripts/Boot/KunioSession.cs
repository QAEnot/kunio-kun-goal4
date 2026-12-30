using Kunio.Game.Content;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core;

namespace Kunio.Client.Boot;

/// <summary>
/// The game data of this run, in memory only: normally the classic content pack (E8), or, as a developer option, the
/// player's ROM. The client never copies the ROM into the project, the export or user:// (only paths are remembered).
/// </summary>
public static class KunioSession
{
    /// <summary>What Core runs on: the pack's sparse ROM or the full ROM.</summary>
    public static ClassicPrgRom? Prg { get; internal set; }

    /// <summary>The loaded content set when the game runs from packs (null with a ROM).</summary>
    public static ResolvedContent? Content { get; internal set; }

    /// <summary>The ROM when the developer option is used (null with a pack).</summary>
    public static ClassicRomImage? Rom { get; internal set; }

    public static string? RomPath { get; internal set; }

    /// <summary>"pack classic@1.0.0" or "ROM", for status lines.</summary>
    public static string? SourceName { get; internal set; }

    /// <summary>
    /// Development only (debug builds): the 2048-byte RAM of a Mesen capture start state to run the match from (the
    /// normal start is <see cref="PowerOn"/>, the "Play" button).
    /// </summary>
    public static byte[]? StartState { get; internal set; }

    /// <summary>E14.m: the original's versus screen shown before <see cref="StartState"/>'s match (<c>MatchStarter.Versus</c>); null: none.</summary>
    public static byte[]? VersusState { get; internal set; }

    /// <summary>E7.j: the team records of <see cref="StartState"/>'s match (MatchStart.Teams); null: the original's tables.</summary>
    public static Kunio.Game.Core.TeamRecord[]? StartTeams { get; internal set; }

    /// <summary>E14.h.5: the pack's sound image (T358's music, <c>sound-image</c>), or null.</summary>
    public static Kunio.Game.Core.ClassicSoundImage? SoundImage
    {
        get
        {
            byte[]? file = Content?.SoundImage;
            if (!ReferenceEquals(file, s_soundFile))
            {
                s_soundFile = file;
                s_sound = file == null ? null : new Kunio.Game.Core.ClassicSoundImage(System.MemoryExtensions.AsSpan(file, 2), (ushort)(file[0] | file[1] << 8));
            }
            return s_sound;
        }
    }

    /// <summary>E16.c: the pack's sprite image (T358's player graphics, <c>sprite-image</c>), or null.</summary>
    public static Kunio.Game.Core.Sprites.T358SpriteImage? SpriteImage
    {
        get
        {
            byte[]? file = Content?.SpriteImage;
            if (!ReferenceEquals(file, s_spriteFile))
            {
                s_spriteFile = file;
                s_sprites = file == null ? null : Kunio.Game.Core.Sprites.T358SpriteImage.Parse(file);
            }
            return s_sprites;
        }
    }

    /// <summary>E7.u: the sprite image's team that draws mod team <paramref name="entry"/>'s own art (added to the image once per
    /// content), or -1 when it has none or there is no image.</summary>
    public static int ArtTeam(Kunio.Game.Content.TeamFiles.TeamEntry entry)
    {
        if (SpriteImage is not { } image || entry.ArtData is not { } data || entry.IsClassic) return -1;
        if (!ReferenceEquals(s_artContent, Content) || !ReferenceEquals(s_artImage, image))
        {
            image.ClearArt();
            s_artTeams.Clear();
            s_artContent = Content;
            s_artImage = image;
        }
        if (s_artTeams.TryGetValue(entry.StableId, out int team)) return team;
        try { team = image.AddArt(Kunio.Game.Core.Sprites.TeamArt.Parse(data), entry.ClassicIndex); }
        catch (System.FormatException) { team = -1; }
        s_artTeams[entry.StableId] = team;
        return team;
    }

    private static object? s_artContent;
    private static Kunio.Game.Core.Sprites.T358SpriteImage? s_artImage;
    private static readonly System.Collections.Generic.Dictionary<string, int> s_artTeams = new();

    /// <summary>E22.c: the pack's stadium image (T358's stadium tiles and "GOAL!" band, <c>stadium-image</c>), or null.</summary>
    public static Kunio.Game.Presentation.Modern.StadiumArt? Stadium
    {
        get
        {
            byte[]? file = Content?.StadiumImage;
            if (!ReferenceEquals(file, s_stadiumFile))
            {
                s_stadiumFile = file;
                s_stadium = file == null ? null : new Kunio.Game.Presentation.Modern.StadiumArt(Kunio.Game.Content.Packs.T358Stadium.Palette(file),
                    Kunio.Game.Content.Packs.T358Stadium.TilePixelValues(file), Kunio.Game.Content.Packs.T358Stadium.HudPixelValues(file), Prg);
            }
            return s_stadium;
        }
    }

    private static byte[]? s_stadiumFile;
    private static Kunio.Game.Presentation.Modern.StadiumArt? s_stadium;
    private static byte[]? s_spriteFile;
    private static Kunio.Game.Core.Sprites.T358SpriteImage? s_sprites;
    private static byte[]? s_soundFile;
    private static Kunio.Game.Core.ClassicSoundImage? s_sound;

    /// <summary>E14.n: the match held at a break between halves while the captains are in the locker room; the match scene takes it back.</summary>
    public static Kunio.Client.Video.PpuFrameSource? HeldMatch { get; internal set; }

    /// <summary>The match of the new menus (E14.e): its config; <see cref="StartState"/> is <c>MatchStarter</c>'s first step. Null for the
    /// original's flow (power-on or a capture).</summary>
    public static Kunio.Game.Core.Flow.MatchConfig? Config { get; internal set; }

    public static Kunio.Game.Core.Flow.ClassicCareer? Career { get; internal set; }
    internal static CoachMatch? Coach { get; set; }
    internal static IMatchObserver? HeldCareerObserver { get; set; }

    /// <summary>E22.g: the console's Reset: the match (also one held at a break), the menus' choices, the series, kits and plans back
    /// to a fresh start; the loaded game data stays.</summary>
    public static void ResetGame()
    {
        Career = null;
        Coach = null;
        try { HeldCareerObserver?.End(false); }
        catch (System.Exception e) { Godot.GD.PrintErr($"Referee stopped: {e.Message}"); }
        HeldCareerObserver = null;
        ClearFixture();
        TeamChoice.Clear();
        Kunio.Client.Ui.Screens.TeamSelectView.Retry = null;
        MatchKitChoice.ClearPicks();
        Kunio.Client.Ui.Screens.MainMenuView.Chosen = null;
        Kunio.Client.Ui.Screens.MainMenuView.HostInterval = Kunio.Game.Core.Flow.Series.DefaultHostInterval;
        Kunio.Client.Ui.Screens.MainMenuView.WinTarget = Kunio.Client.Ui.Screens.MainMenuScreen.DefaultTarget;
        Kunio.Client.Video.HighlightSession.Local.Clear();
        Kunio.Client.Ui.Screens.ResultsView.EndedEarly = false;
        Kunio.Client.Ui.Screens.ResultsView.Recording = null;
        Kunio.Client.Ui.Screens.TeamSelectView.Series = null;
        Kunio.Client.Ui.Screens.TeamSelectView.NextMatch = null;
        Kunio.Client.Ui.Screens.MatchSettingsView.NextMatch = null;
        Kunio.Client.Ui.Screens.ResultsView.Last = null;
    }

    // The start RAM and controller snapshots are only read by OpenMatch. The lobby
    // config and tactics, however, may have changed since that first kickoff.
    internal static Game.Core.Flow.MatchConfig? OpeningConfig;
    internal static bool Restarting { get; set; }

    internal static void RestartMatch()
    {
        HeldMatch?.Dispose();
        HeldMatch = null;
        Config = OpeningConfig!;
        VersusState = null;
        Restarting = true;
        Ui.Screens.LockerRoomView.Half = 1;
        Ui.Screens.LockerRoomView.Turn = 0;
        var opening = new ClassicMatchState(StartState!);
        Ui.Screens.LockerRoomView.Music = opening.FieldTune;
        for (int team = 0; team < 2; team++)
            Ui.Screens.TacticsView.Plans[team] = opening.Team(team ^ Config.HostTeam).Tactics;
        Video.HighlightSession.Local.DiscardGame(Ui.Screens.TeamSelectView.Series!.Games + 1);
    }

    internal static bool EndMinibattle()
    {
        if (Ui.Screens.TeamSelectView.Series is not { Games: > 0 } series)
        {
            ResetGame();
            return false;
        }

        // Last and Recording still identify the most recent full-time result.
        ClearFixture();
        series.ClearPick(0);
        series.ClearPick(1);
        Video.HighlightSession.Local.DiscardGame(series.Games + 1);
        Ui.Screens.ResultsView.EndedEarly = true;
        return true;
    }

    internal static void ReturnToTeams()
    {
        Kunio.Client.Ui.Screens.TeamSelectView.RetryGame(Config!);
        ClearFixture();
        Kunio.Client.Video.HighlightSession.Local.DiscardGame(Kunio.Client.Ui.Screens.TeamSelectView.Series!.Games + 1);
    }

    private static void ClearFixture()
    {
        StadiumChoice.Reset();
        HeldMatch?.Dispose();
        HeldMatch = null;
        Config = null;
        OpeningConfig = null;
        Restarting = false;
        StartState = null;
        StartTeams = null;
        VersusState = null;
        StartHumans = null;
        PadHumans = new byte[] { 1, 2, 3, 4 };
        PowerOn = false;
        MatchKitChoice.Reset();
        Kunio.Client.Ui.Screens.LockerRoomView.Half = 1;
        Kunio.Client.Ui.Screens.LockerRoomView.Turn = 0;
        Kunio.Client.Ui.Screens.LockerRoomView.Music = 0;
        Kunio.Client.Ui.Screens.TacticsView.Plans[0] = Kunio.Client.Ui.Screens.TacticsView.Plans[1] = Kunio.Client.Ui.Screens.TacticsScreen.DefaultPlan;
    }

    /// <summary>Human number (1-12) of each of the four pads in <see cref="Config"/>'s match, 0 = none.</summary>
    public static byte[] PadHumans { get; internal set; } = { 1, 2, 3, 4 };

    /// <summary>E6.h: the humans of <see cref="Config"/>'s extended line-up (<c>HumanControl</c> bytes), null for the four pads' line-up.</summary>
    public static byte[]? StartHumans { get; internal set; }

    /// <summary>Start the game from power-on (title, demo, menus, then the match; E4.8) instead of <see cref="StartState"/>.</summary>
    public static bool PowerOn { get; internal set; }

    /// <summary>Headless smoke run of the match scene (<c>--smoke-capture</c>): seconds to run, then quit; 0 = normal.</summary>
    public static double SmokeMatchSeconds { get; internal set; }

    /// <summary>Headless smoke (<c>--smoke-skip &lt;n&gt;</c>): logic steps run before the clock starts (fast-forward, frames dropped).</summary>
    public static int SmokeSkipSteps { get; internal set; }

    /// <summary>Recording / smoke (<c>--smoke-autoplay</c>): pads 1 and 2 are driven by <c>AutoPads</c> instead of the keyboard.</summary>
    public static bool SmokeAutoplay { get; internal set; }

    /// <summary>The CHR the picture is drawn from: the pack's presentation CHR or the ROM's.</summary>
    public static byte[]? Chr => Content?.PresentationChr ?? Rom?.Prg.Chr.ToArray();

    /// <summary>The display palette (192 bytes) of the content set; null with a ROM or a pack without one.</summary>
    public static byte[]? Palette => Content?.SystemPalette;

    /// <summary>Headless smoke (<c>--smoke-input</c>): hold Right on pad 0 by a synthetic key event and check the player moves.</summary>
    public static bool SmokeInput { get; internal set; }

    /// <summary>Smoke (<c>--smoke-screen classic|wide|fill</c>): the screen format instead of the saved setting (E11.e, E19.g).</summary>
    public static Kunio.Client.Settings.ScreenFormat? SmokeScreen { get; internal set; }
    /// <summary>Smoke (<c>--smoke-window 1920x1080,1280x1024</c>, E19.g): window sizes a fill match takes instead of the viewport's,
    /// the first from the start, each next one a second later (a headless run has no window to resize).</summary>
    public static (int Width, int Height)[] SmokeWindows { get; internal set; } = System.Array.Empty<(int, int)>();

    /// <summary>Smoke (<c>--smoke-perf</c>): measure the work of every host frame after the first second (E11.f).</summary>
    public static bool SmokePerf { get; internal set; }

    internal static void UsePack(ResolvedContent content)
    {
        Content = content; Prg = content.Rom; Rom = null; RomPath = null;
        SourceName = "pack " + content.PackList;
    }

    internal static void UseRom(ClassicRomImage rom, string path)
    {
        Rom = rom; RomPath = path; Prg = rom.Prg; Content = null;
        SourceName = "ROM";
    }
}
