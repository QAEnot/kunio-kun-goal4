using Godot;
using System;
using System.Linq;
using Kunio.Client.Boot;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Settings;

/// <summary>
/// The text of the client (E15.a): the built-in tables plus the loaded packs' <c>text</c> files, in the language of the
/// settings (<see cref="ClientSettings.Language"/>, empty = the system's). Rebuilt only when the language or the packs change.
/// </summary>
public static class ClientText
{
    private static Strings? s_strings;
    private static string? s_language;
    private static ResolvedContent? s_content;

    /// <summary>The language the system asks for ("ru", "en", ...), from the OS locale.</summary>
    public static string SystemLanguage => OS.GetLocaleLanguage().ToLowerInvariant();

    /// <summary>The language a setting stands for.</summary>
    public static string Resolve(string setting) => string.IsNullOrEmpty(setting) ? SystemLanguage : setting;

    /// <summary>The interface font: the built-in glyphs and the packs' fonts (E15.b).</summary>
    public static PixelFont Font() => PixelFont.Create(KunioSession.Content?.Fonts);

    /// <summary>The match HUD (E14.f) in the language of <paramref name="settings"/>, drawn with <see cref="Font"/>.</summary>
    public static Hud Hud(ClientSettings settings, MatchConfig? config = null)
    {
        var hud = CreateHud(settings);
        if (config != null)
        {
            var sheets = new TeamSheet?[2];
            for (int side = 0; side < 2; side++)
                if (TeamChoice.Entry(config, side ^ config.HostTeam) is { } entry)
                    sheets[side] = TeamSheet.Of(entry, For(settings));
            hud.CustomPlayerName = (side, character) =>
                sheets[side]?.Characters[character] is { NumericFallback: false } player ? player.Name : null;
        }
        hud.WarmUp();
        return hud;
    }

    internal static Hud CreateHud(ClientSettings settings)
    {
        Strings t = For(settings);
        PixelFont font = Font();
        var labels = new HudLabels
        {
            Time = t["hud.time"], Score = t["hud.score"], Game = t["hud.game"], Series = t["hud.series"], Pause = t["hud.pause"],
            Wind = t["hud.wind"], Humidity = t["hud.humidity"], Rain = t["hud.rain"], Storm = t["hud.storm"], Tornado = t["hud.tornado"],
        };
        var hud = new Hud(c => font.Glyph(c).ToArray(), labels, KunioSession.SpriteImage, t.Get) { ShowCommentator = settings.Commentator };
        LoadCommentator(hud, RomPicker.ModsFolder(), font);
        return hud;
    }

    internal static void LoadCommentator(Hud hud, string mods, PixelFont font)
    {
        try
        {
            var file = CommentatorFile.Load(mods, font, CommentaryEvents.Keys);
            foreach (string eventId in file.Reactions.Keys)
                hud.BindCommentaryVariants(eventId, file.Variants(eventId).Select(Track).ToArray());
        }
        catch (Exception e) when (StadiumLibrary.FileError(e))
        {
            GD.PushWarning($"commentator.json: {e.Message}");
        }
    }

    internal static CommentatorTrack Track(CommentatorCue[] cues) =>
        new(cues.Select(c => new CommentatorTrack.Cue(c.First, c.Second, c.Ticks,
            (StadiumSkin.Playback)(c.Portrait?.Mode ?? ClipMode.Loop),
            c.Portrait?.Frames.Select(f => (f.Ticks, f.Pixels)).ToArray() ?? [])).ToArray());

    /// <summary>The strings for <paramref name="settings"/>.</summary>
    public static Strings For(ClientSettings settings)
    {
        string language = Resolve(settings.Language);
        if (s_strings == null || s_language != language || !ReferenceEquals(s_content, KunioSession.Content))
        {
            s_content = KunioSession.Content;
            s_language = language;
            s_strings = Strings.Create(language, s_content?.Text);
        }
        return s_strings;
    }
}

// Keys identify situations before the localized alternatives rotate.
internal static class CommentaryEvents
{
    internal static readonly (string Key, string Ru, string En)[] All =
    [
        ("hud.live", "В эфире · без событий", "Live · idle"),
        ("hud.goal", "Гол", "Goal"),
        ("own_goal", "Автогол", "Own goal"),
        ("hud.shot", "Удар", "Shot"),
        ("hud.super", "Суперудар", "Super shot"),
        ("pass_shot", "Пас-удар", "Pass shot"),
        ("hud.post", "Штанга или перекладина", "Post or crossbar"),
        ("hud.catch", "Вратарь поймал мяч", "Keeper catch"),
        ("hud.parry", "Вратарь отбил мяч", "Keeper parry"),
        ("hud.pass", "Пас", "Pass"),
        ("hud.possession", "Владение мячом", "Possession"),
        ("hud.dribble", "Ведение мяча", "Dribbling"),
        ("keeper_ball", "Мяч у вратаря", "Keeper in possession"),
        ("hud.foul", "Фол вне штрафной", "Foul outside box"),
        ("hud.box", "Фол в штрафной", "Foul in box"),
        ("hud.free", "Штрафной удар", "Free kick"),
        ("hud.spot", "Пенальти", "Penalty"),
        ("hud.corner", "Угловой", "Corner"),
        ("hud.out", "Аут", "Throw-in"),
        ("hud.kick", "От ворот", "Goal kick"),
        ("hud.thirty", "Осталось 30 секунд", "30 seconds left"),
        ("hud.ten", "Осталось 10 секунд", "10 seconds left"),
        ("hud.added", "Добавленное время", "Added time"),
        ("hud.hurry", "Концовка · пас", "Close finish · pass"),
        ("hud.chance", "Концовка · удар", "Close finish · shot"),
        ("late_super", "Концовка · суперудар", "Close finish · super"),
        ("hud.level", "Концовка · сравняли", "Late equalizer"),
        ("hud.late_goal", "Концовка · вышли вперёд", "Late lead"),
        ("hud.so_close", "Концовка · каркас", "Close finish · post"),
        ("hud.rescue", "Концовка · спасение", "Close finish · save"),
        ("hud.tea", "Перерыв · чай", "Half-time · tea"),
        ("hud.shootout", "Назначена серия пенальти", "Shootout announced"),
        ("shootout_kick", "Удар в серии пенальти", "Shootout kick"),
        ("hud.encore", "Финал · прыжок", "Full time · jump"),
        ("hud.enough", "Финал · бутылка", "Full time · bottle"),
        ("hud.breathe", "Финал · облегчение", "Full time · relief")
    ];

    internal static readonly System.Collections.Generic.IReadOnlySet<string> Keys = All.Select(e => e.Key).ToHashSet();
}
