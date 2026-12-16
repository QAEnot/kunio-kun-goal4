using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Kunio.Game.Content.Text;

namespace Kunio.Game.Content.TeamFiles
{
    /// <summary>
    /// E27.p: <c>//</c> comments in the super files the editor writes (format 1 export, format 2 super), in the editor's language. A writer
    /// puts a marker property <c>"//": "id|arg|…"</c> before the property it explains (never last in its object, so the commas stay right);
    /// <see cref="Apply"/> turns each marker line into comment lines (text id from data/text, a <c>\n</c> in the text starts a new line).
    /// The readers skip comments (<see cref="ReadOptions"/>); the gameplay hash is of the parsed super, so comments never change it.
    /// </summary>
    public static class JsonNotes
    {
        private const string Marker = "\"//\": \"";

        /// <summary>How the game reads super files: comments skipped, trailing commas allowed (hand-edited files).</summary>
        public static JsonDocumentOptions ReadOptions => new JsonDocumentOptions
        {
            MaxDepth = 64, CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
        };

        /// <summary>A marker for text <paramref name="id"/> (formatted with <paramref name="args"/>); nothing without <paramref name="notes"/>.</summary>
        public static void Note(Utf8JsonWriter w, Strings? notes, string id, params object[] args)
        {
            if (w is null) throw new ArgumentNullException(nameof(w));
            if (notes == null) return;
            var value = new StringBuilder(id);
            foreach (object a in args) value.Append('|').Append(Convert.ToString(a, CultureInfo.InvariantCulture));
            w.WriteString("//", value.ToString());
        }

        /// <summary>The written JSON with every marker line replaced by its comment lines (indented as the marker).</summary>
        public static byte[] Apply(byte[] json, Strings? notes)
        {
            if (json is null) throw new ArgumentNullException(nameof(json));
            if (notes == null) return json;
            string text = Encoding.UTF8.GetString(json);
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            var lines = new List<string>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                string body = line.TrimStart(' ');
                if (!body.StartsWith(Marker, StringComparison.Ordinal))
                {
                    lines.Add(line);
                    continue;
                }
                string indent = line.Substring(0, line.Length - body.Length);
                string value = body.Substring(Marker.Length, body.LastIndexOf('"') - Marker.Length);
                string[] parts = value.Split('|');
                string comment = parts.Length == 1 ? notes[parts[0]] : notes.Format(parts[0], parts[1..]);
                foreach (string c in comment.Split('\n'))
                    lines.Add(c.Length == 0 ? indent + "//" : indent + "// " + c);
            }
            return Encoding.UTF8.GetBytes(string.Join(newline, lines));
        }
    }
}
