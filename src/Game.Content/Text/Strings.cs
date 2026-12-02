using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Kunio.Game.Content.Packs;

namespace Kunio.Game.Content.Text
{
    /// <summary>
    /// All player-facing text in one language (E15.a). Built from the game's own tables (data/text, built in) and the
    /// <c>text</c> files of the loaded packs in load order: a later table changes the ids it lists, or adds a language.
    /// A missing id falls back to English, then to the id itself, so a gap is visible and never crashes a screen.
    /// </summary>
    public sealed class Strings
    {
        /// <summary>The fallback language; every built-in id exists in it.</summary>
        public const string Fallback = "en";

        private static readonly Lazy<IReadOnlyList<TextTable>> s_builtIn = new Lazy<IReadOnlyList<TextTable>>(LoadBuiltIn);

        private readonly Dictionary<string, Dictionary<string, string>> _byLanguage;
        private readonly Dictionary<string, string> _names;
        private readonly Dictionary<string, string> _current, _fallback;

        private Strings(Dictionary<string, Dictionary<string, string>> byLanguage, Dictionary<string, string> names, string language)
        {
            _byLanguage = byLanguage;
            _names = names;
            Language = byLanguage.ContainsKey(language) ? language : Fallback;
            _current = byLanguage[Language];
            _fallback = byLanguage[Fallback];
        }

        /// <summary>The game's own tables (data/text/*.json, embedded), English first.</summary>
        public static IReadOnlyList<TextTable> BuiltIn => s_builtIn.Value;

        /// <summary>The built-in tables, then <paramref name="tables"/> in order, shown in <paramref name="language"/> (English when
        /// no table has that language).</summary>
        public static Strings Create(string? language, IEnumerable<TextTable>? tables = null)
        {
            var byLanguage = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (TextTable t in BuiltIn.Concat(tables ?? Enumerable.Empty<TextTable>()))
            {
                if (!byLanguage.TryGetValue(t.Language, out Dictionary<string, string>? map))
                    byLanguage[t.Language] = map = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (KeyValuePair<string, string> s in t.Strings) map[s.Key] = s.Value;
                names[t.Language] = t.Name;
            }
            return new Strings(byLanguage, names, language ?? Fallback);
        }

        /// <summary>The same tables in another language.</summary>
        public Strings WithLanguage(string? language) => new Strings(_byLanguage, _names, language ?? Fallback);

        /// <summary>The language shown: the one asked for, or <see cref="Fallback"/> when no table has it.</summary>
        public string Language { get; }

        /// <summary>Every language with a table: code and own name, English first, then by code.</summary>
        public IReadOnlyList<(string Code, string Name)> Languages =>
            _names.OrderBy(n => n.Key == Fallback ? 0 : 1).ThenBy(n => n.Key, StringComparer.Ordinal).Select(n => (n.Key, n.Value)).ToList();

        /// <summary>The text of <paramref name="id"/>: in <see cref="Language"/>, else English, else the id.</summary>
        public string this[string id] => Get(id);

        public string Get(string id)
        {
            if (id is null) throw new ArgumentNullException(nameof(id));
            return _current.TryGetValue(id, out string? text) || _fallback.TryGetValue(id, out text) ? text : id;
        }

        /// <summary>True when <paramref name="id"/> has a text in <see cref="Language"/> itself (no fallback).</summary>
        public bool Has(string id) => _current.ContainsKey(id);

        /// <summary><see cref="Get"/> with <c>{0}</c>, <c>{1}</c>… replaced (invariant culture). A malformed text is returned as is.</summary>
        public string Format(string id, params object[] args)
        {
            string text = Get(id);
            try { return string.Format(CultureInfo.InvariantCulture, text, args); }
            catch (FormatException) { return text; }
        }

        private static IReadOnlyList<TextTable> LoadBuiltIn()
        {
            var tables = new List<TextTable>();
            var assembly = typeof(Strings).Assembly;
            foreach (string resource in assembly.GetManifestResourceNames().Where(n => n.StartsWith("text/", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal))
            {
                using Stream stream = assembly.GetManifestResourceStream(resource)!;
                using var memory = new MemoryStream();
                stream.CopyTo(memory);
                tables.Add(TextTable.Parse(memory.ToArray(), "built-in", resource));
            }
            if (!tables.Any(t => t.Language == Fallback)) throw new InvalidOperationException("The built-in text has no English table.");
            return tables.OrderBy(t => t.Language == Fallback ? 0 : 1).ThenBy(t => t.Language, StringComparer.Ordinal).ToList();
        }
    }
}
