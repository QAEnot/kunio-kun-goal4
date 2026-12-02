using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;
using Kunio.Game.Content.Packs;

namespace Kunio.Game.Content.Text
{
    /// <summary>
    /// One <c>text/&lt;lang&gt;.json</c> file (docs/CONTENT_PACKS.md §3.10, E15.a): the language code, its own name and ids → text.
    /// <code>{ "language": "ru", "name": "Русский", "strings": { "options.title": "Настройки" } }</code>
    /// Placeholders <c>{0}</c>, <c>{1}</c>… are filled by <see cref="Strings.Format"/>.
    /// </summary>
    public sealed class TextTable
    {
        public const int MaxStrings = 4096, MaxIdLength = 64, MaxTextLength = 1000, MaxNameLength = 40;

        private static readonly Regex LanguagePattern = new Regex("^[a-z]{2,3}(-[a-z0-9]{2,8})?$", RegexOptions.CultureInvariant);
        private static readonly Regex IdPattern = new Regex("^[a-z0-9]+([._-][a-z0-9]+)*$", RegexOptions.CultureInvariant);

        private TextTable(string language, string name, IReadOnlyDictionary<string, string> strings)
        {
            Language = language; Name = name; Strings = strings;
        }

        /// <summary>Lowercase code such as <c>en</c>, <c>ru</c> or <c>pt-br</c>.</summary>
        public string Language { get; }

        /// <summary>The language's own name, shown in the language setting.</summary>
        public string Name { get; }

        public IReadOnlyDictionary<string, string> Strings { get; }

        /// <summary>Is <paramref name="code"/> a language code of the format?</summary>
        public static bool IsLanguage(string? code) => code != null && LanguagePattern.IsMatch(code);

        /// <summary>Parses and validates a text file; errors are <see cref="PackValidationException"/> naming <paramref name="packId"/> and
        /// <paramref name="path"/>. When the path is <c>text/&lt;lang&gt;.json</c> the language must match it.</summary>
        public static TextTable Parse(byte[] json, string? packId, string path)
        {
            if (json is null) throw new ArgumentNullException(nameof(json));
            if (json.Length > ContentPack.MaxJsonBytes) throw Error(PackError.LimitExceeded, packId, path, "JSON file larger than 4 MiB");
            JsonDocument doc;
            try { doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 64 }); }
            catch (JsonException e) { throw Error(PackError.ManifestInvalid, packId, path, $"not valid JSON: {e.Message}"); }
            using (doc)
            {
                JsonElement root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) throw Error(PackError.ManifestInvalid, packId, path, "expected {\"language\", \"name\", \"strings\"}");
                foreach (JsonProperty p in root.EnumerateObject())
                    if (p.Name != "language" && p.Name != "name" && p.Name != "strings") throw Error(PackError.UnknownField, packId, path, $"unknown field '/{p.Name}'");

                string language = String(root, "language", packId, path);
                if (!IsLanguage(language)) throw Error(PackError.InvalidValue, packId, path, $"'/language' \"{language}\" is not a language code such as \"en\" or \"pt-br\"");
                if (path.StartsWith("text/", StringComparison.Ordinal) && path != $"text/{language}.json")
                    throw Error(PackError.InvalidValue, packId, path, $"a text file of language \"{language}\" is text/{language}.json");
                string name = String(root, "name", packId, path);
                if (name.Length < 1 || name.Length > MaxNameLength || HasControl(name, false))
                    throw Error(PackError.InvalidValue, packId, path, $"'/name' must have 1..{MaxNameLength} characters and no control characters");

                if (!root.TryGetProperty("strings", out JsonElement strings) || strings.ValueKind != JsonValueKind.Object)
                    throw Error(PackError.ManifestInvalid, packId, path, "missing object '/strings'");
                var map = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (JsonProperty p in strings.EnumerateObject())
                {
                    if (p.Name.Length > MaxIdLength || !IdPattern.IsMatch(p.Name))
                        throw Error(PackError.InvalidValue, packId, path, $"id \"{p.Name}\" must be lowercase words joined by '.', '_' or '-' (at most {MaxIdLength} characters)");
                    if (p.Value.ValueKind != JsonValueKind.String) throw Error(PackError.InvalidValue, packId, path, $"'/strings/{p.Name}' must be a string");
                    string text = p.Value.GetString()!;
                    if (text.Length > MaxTextLength || HasControl(text, true))
                        throw Error(PackError.InvalidValue, packId, path, $"'/strings/{p.Name}' must have at most {MaxTextLength} characters and no control characters but line breaks");
                    if (!map.TryAdd(p.Name, text)) throw Error(PackError.InvalidValue, packId, path, $"id \"{p.Name}\" is listed twice");
                    if (map.Count > MaxStrings) throw Error(PackError.LimitExceeded, packId, path, $"more than {MaxStrings} strings");
                }
                return new TextTable(language, name, map);
            }
        }

        private static bool HasControl(string text, bool lineBreaks)
        {
            foreach (char c in text)
                if (char.IsControl(c) && !(lineBreaks && c == '\n')) return true;
            return false;
        }

        private static string String(JsonElement obj, string field, string? packId, string path)
        {
            if (!obj.TryGetProperty(field, out JsonElement v) || v.ValueKind != JsonValueKind.String)
                throw Error(PackError.ManifestInvalid, packId, path, $"missing string field '/{field}'");
            return v.GetString()!;
        }

        private static PackValidationException Error(PackError code, string? packId, string path, string detail) =>
            new PackValidationException(code, packId, path, detail);
    }
}
