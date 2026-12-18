using System;
using System.Globalization;
using System.Text;

namespace Kunio.Game.Net.Client
{
    /// <summary>E31.b: what a paste puts into a field: the value and, for an address pasted as <c>host:port</c>, the port.</summary>
    public sealed class PastedText
    {
        public PastedText(string value, string? port = null)
        {
            Value = value;
            Port = port;
        }

        public string Value { get; }

        /// <summary>The port of an <c>address:port</c> paste (goes into the Порт field), null for none.</summary>
        public string? Port { get; }
    }

    /// <summary>
    /// E31.b (developer 2026-12-17): the clipboard text for a typed field of the network screen, checked before it reaches the field.
    /// The field numbers are those of the screen (<see cref="ConfigName"/> .. <see cref="Password"/>). Only the first line counts,
    /// trimmed; control characters refuse the paste. Адрес: letters, digits and <c>. - : [ ]</c> (a host name, IPv4, IPv6, with
    /// <c>:port</c> split off when there is exactly one colon or after <c>]</c>); Порт: digits 1-65535; the names and the key: printable
    /// text within the field's limit (Имя игрока at most 32 UTF-8 bytes). Null: nothing valid to paste.
    /// </summary>
    public static class FieldPaste
    {
        public const int ConfigName = 0, Address = 1, Port = 2, Key = 3, PlayerName = 4, Password = 5;

        /// <summary>The fields' length limits in characters (the player name also in UTF-8 bytes), as the screen types them.</summary>
        public static readonly int[] Limits = { 32, 64, 5, 32, 32, 64 };

        public static PastedText? Clean(int field, string? clipboard)
        {
            if (field < ConfigName || field > Password) throw new ArgumentOutOfRangeException(nameof(field));
            if (string.IsNullOrEmpty(clipboard)) return null;
            string text = clipboard!;
            int end = text.IndexOfAny(new[] { '\r', '\n' });
            if (end >= 0) text = text.Substring(0, end);
            text = text.Trim();
            if (text.Length == 0) return null;
            foreach (char c in text)
                if (char.IsControl(c) || char.IsSurrogate(c)) return null;
            switch (field)
            {
                case Address: return CleanAddress(text);
                case Port: return IsPort(text) ? new PastedText(text) : null;
                case PlayerName:
                    return text.Length <= Limits[field] && Encoding.UTF8.GetByteCount(text) <= 32 ? new PastedText(text) : null;
                default:
                    return text.Length <= Limits[field] ? new PastedText(text) : null;
            }
        }

        private static PastedText? CleanAddress(string text)
        {
            foreach (char c in text)
                if (!(c < 128 && char.IsLetterOrDigit(c)) && c != '.' && c != '-' && c != ':' && c != '[' && c != ']') return null;
            string host = text;
            string? port = null;
            if (text.StartsWith("[", StringComparison.Ordinal))
            {
                int close = text.IndexOf(']');
                if (close < 2) return null;
                string rest = text.Substring(close + 1);
                if (rest.Length > 0)
                {
                    if (rest[0] != ':' || !IsPort(rest.Substring(1))) return null;
                    port = rest.Substring(1);
                }
                host = text.Substring(1, close - 1);
                if (host.IndexOfAny(new[] { '[', ']' }) >= 0) return null;
            }
            else if (text.IndexOfAny(new[] { '[', ']' }) >= 0) return null;
            else
            {
                int colon = text.IndexOf(':');
                if (colon >= 0 && colon == text.LastIndexOf(':'))                 // host:port (IPv6 has more colons)
                {
                    if (colon == 0 || !IsPort(text.Substring(colon + 1))) return null;
                    host = text.Substring(0, colon);
                    port = text.Substring(colon + 1);
                }
            }
            if (host.Length == 0 || host.Length > Limits[Address] || host.StartsWith(".", StringComparison.Ordinal)
                || host.StartsWith("-", StringComparison.Ordinal))
                return null;
            return new PastedText(host, port);
        }

        private static bool IsPort(string text)
        {
            if (text.Length == 0 || text.Length > 5) return false;
            foreach (char c in text) if (c < '0' || c > '9') return false;
            int port = int.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);
            return port >= 1 && port <= 65535;
        }
    }
}
