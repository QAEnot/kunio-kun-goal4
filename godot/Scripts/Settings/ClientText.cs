using Godot;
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
            hud.CustomPlayerName = (side, character) => sheets[side]?.Characters[character].Name;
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
        return new Hud(c => font.Glyph(c).ToArray(), labels, KunioSession.SpriteImage, t.Get) { ShowCommentator = settings.Commentator };
    }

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
