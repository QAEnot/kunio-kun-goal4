using Godot;
using Kunio.Client.Boot;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;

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
