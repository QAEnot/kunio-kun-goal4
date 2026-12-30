using System;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Settings;

public enum WindowMode { Windowed, Fullscreen, Borderless }

public enum AspectMode { SquarePixels, Nes8x7 }

/// <summary>The screen format (E11.e): the classic 256 × 240 window, the 416 × 234 (16:9) view, or the field filling the window
/// (E19: a canvas that follows the window, rule area 640 × 256). It is also the match's visibility rule (E11.g, E19.b), so it
/// takes effect when a match starts.</summary>
public enum ScreenFormat { Classic, Wide, Fill }

public enum ScreenFilter { Nearest, Linear }

/// <summary>
/// Every player-facing option of the client (plan requirement 8) with its default. Plain C#: no Godot types, so it can
/// be checked anywhere. <see cref="Validate"/> clamps values a hand-edited file may contain.
/// </summary>
public sealed class ClientSettings
{
    public const int MinWidth = 256, MinHeight = 240, MaxSize = 16384;

    // video
    public WindowMode WindowMode { get; set; } = WindowMode.Windowed;
    public int WindowWidth { get; set; } = 1024;
    public int WindowHeight { get; set; } = 720;
    public bool IntegerScaling { get; set; } = true;
    public AspectMode Aspect { get; set; } = AspectMode.Nes8x7;
    /// <summary>16:9 by default (developer, 2026-11-25). Pixels are square in 16:9; <see cref="Aspect"/> applies to 4:3.</summary>
    public ScreenFormat Screen { get; set; } = ScreenFormat.Wide;
    public ScreenFilter Filter { get; set; } = ScreenFilter.Nearest;
    public bool VSync { get; set; } = true;
    public bool SmoothCamera { get; set; } = true;
    public bool SmoothMotion { get; set; }
    // Player preferences are narrower than the rates supported by replays and servers.
    internal static readonly int[] PlayerRates = { 20, 30 };
    public int SimulationFps { get; set; } = PlayerRates[0];

    // audio
    /// <summary>0..100.</summary>
    public int MasterVolume { get; set; } = 80;

    // interface
    /// <summary>Language code of the text (E15.a), e.g. "ru" or "en"; empty = the system's. A language no table has shows English.</summary>
    public string Language { get; set; } = "";

    /// <summary>Local HUD portrait and match calls, independent of the referee's reports.</summary>
    public bool Commentator { get; set; } = true;

    // gameplay
    /// <summary>Count presses shorter than one logic step (E4.4.c PadReader.TapBuffer); off = like the NES.</summary>
    public bool TapBuffer { get; set; }

    /// <summary>E23: the super shots of the new modes, the original's or the T358 hack's (developer, 2026-12-09: default Hack). A
    /// hosted network match takes the host's value.</summary>
    public Kunio.Game.Core.Flow.ShotRule ShotRule { get; set; } = Kunio.Game.Core.Flow.ShotRule.Hack;

    /// <summary>E32.f: the character skills of the new modes, the original's or the T358 hack's (developer, 2026-12-18: default Hack). A
    /// hosted network match takes the host's value.</summary>
    public Kunio.Game.Core.Flow.SkillRule SkillRule { get; set; } = Kunio.Game.Core.Flow.SkillRule.Hack;

    public bool SeriesHighlights { get; set; } = true;
    public bool GoalReplays { get; set; } = true;
    public int ReplaySeconds { get; set; } = GoalReplay.MaxSeconds;
    public int ReplaySlowdown { get; set; } = GoalReplay.MaxSlowdown;

    // kits
    /// <summary>E20.h: the kit each team was last given by a human (index: team id 0-13), in <c>KitPick</c>'s saved form ("0A3A":
    /// field then keeper kit byte), or "" for none yet (the side's default).</summary>
    public string[] Kits { get; set; } = NewKits();

    public const int KitTeams = 14;

    /// <summary>E7.o: teams not offered on team select (stable ids, docs/CONTENT_PACKS.md §3.19); they still load.</summary>
    public string[] HiddenTeams { get; set; } = Array.Empty<string>();

    /// <summary>E7.k: the load order of the mods folder (folder names, top first); folders not listed load after them by name.</summary>
    public string[] Mods { get; set; } = Array.Empty<string>();

    private static string[] NewKits()
    {
        var kits = new string[KitTeams];
        for (int i = 0; i < kits.Length; i++) kits[i] = "";
        return kits;
    }

    public ClientSettings Clone()
    {
        var c = (ClientSettings)MemberwiseClone();
        c.Kits = (string[])Kits.Clone();
        c.HiddenTeams = (string[])HiddenTeams.Clone();
        c.Mods = (string[])Mods.Clone();
        return c;
    }

    /// <summary>Clamps every value to its domain; returns true when something had to change.</summary>
    public bool Validate()
    {
        bool changed = false;
        if (!Enum.IsDefined(WindowMode)) { WindowMode = WindowMode.Windowed; changed = true; }
        if (!Enum.IsDefined(Aspect)) { Aspect = AspectMode.Nes8x7; changed = true; }
        if (!Enum.IsDefined(Screen)) { Screen = ScreenFormat.Wide; changed = true; }
        if (!Enum.IsDefined(Filter)) { Filter = ScreenFilter.Nearest; changed = true; }
        int w = Math.Clamp(WindowWidth, MinWidth, MaxSize), h = Math.Clamp(WindowHeight, MinHeight, MaxSize);
        if (w != WindowWidth || h != WindowHeight) { WindowWidth = w; WindowHeight = h; changed = true; }
        if (!GoalReplay.ValidWindow(ReplaySeconds)) { ReplaySeconds = GoalReplay.MaxSeconds; changed = true; }
        if (ReplaySlowdown is < GoalReplay.MinSlowdown or > GoalReplay.MaxSlowdown) { ReplaySlowdown = GoalReplay.MaxSlowdown; changed = true; }
        if (Array.IndexOf(PlayerRates, SimulationFps) < 0) { SimulationFps = PlayerRates[0]; changed = true; }
        if (Language is null || Language.Length > 0 && !Kunio.Game.Content.Text.TextTable.IsLanguage(Language)) { Language = ""; changed = true; }
        if (Kits is null || Kits.Length != KitTeams) { string[] old = Kits ?? Array.Empty<string>(); Kits = NewKits(); Array.Copy(old, Kits, Math.Min(old.Length, KitTeams)); changed = true; }
        for (int i = 0; i < KitTeams; i++)
            if (Kits[i] is null || Kits[i].Length > 0 && !Kunio.Game.Presentation.Modern.KitPick.TryParse(Kits[i], out _)) { Kits[i] = ""; changed = true; }
        if (HiddenTeams is null || System.Linq.Enumerable.Any(HiddenTeams, h => string.IsNullOrEmpty(h)))
        { HiddenTeams = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Where(HiddenTeams ?? Array.Empty<string>(), h => !string.IsNullOrEmpty(h))); changed = true; }
        if (Mods is null || System.Linq.Enumerable.Any(Mods, m => string.IsNullOrEmpty(m)))
        { Mods = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Where(Mods ?? Array.Empty<string>(), m => !string.IsNullOrEmpty(m))); changed = true; }
        int v = Math.Clamp(MasterVolume, 0, 100);
        if (v != MasterVolume) { MasterVolume = v; changed = true; }
        return changed;
    }

    public override bool Equals(object? obj) =>
        obj is ClientSettings o && o.WindowMode == WindowMode && o.WindowWidth == WindowWidth && o.WindowHeight == WindowHeight
        && o.IntegerScaling == IntegerScaling && o.Aspect == Aspect && o.Screen == Screen && o.Filter == Filter && o.VSync == VSync
        && o.SmoothCamera == SmoothCamera && o.SmoothMotion == SmoothMotion && o.SimulationFps == SimulationFps
        && o.Commentator == Commentator && o.MasterVolume == MasterVolume && o.TapBuffer == TapBuffer && o.Language == Language
        && o.ReplaySeconds == ReplaySeconds && o.ReplaySlowdown == ReplaySlowdown
        && o.SeriesHighlights == SeriesHighlights && o.GoalReplays == GoalReplays && o.ShotRule == ShotRule && o.SkillRule == SkillRule
        && System.Linq.Enumerable.SequenceEqual(o.Kits, Kits) && System.Linq.Enumerable.SequenceEqual(o.HiddenTeams, HiddenTeams)
        && System.Linq.Enumerable.SequenceEqual(o.Mods, Mods);

    public override int GetHashCode() => HashCode.Combine(WindowMode, WindowWidth, WindowHeight, Aspect, Commentator, MasterVolume);
}
