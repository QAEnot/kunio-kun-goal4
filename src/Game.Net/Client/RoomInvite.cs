using System;
using System.Net;
using System.Text;

namespace Kunio.Game.Net.Client
{
    /// <summary>Private invitation data. Version 1 contains a reusable room key.
    /// Version 2 contains a server-issued pass and works only on direct connections.</summary>
    public sealed class RoomInvite
    {
        private const string Prefix = "KUNIO|1|";
        public const int Limit = 224;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        public bool Ticket { get; private set; }
        public bool Mednafen { get; }
        public string Address { get; }
        public string Port { get; }
        public string Key { get; }

        private RoomInvite(bool mednafen, string address, string port, string key)
        {
            Mednafen = mednafen;
            Address = address;
            Port = port;
            Key = key;
        }

        public static bool LooksLike(string text) => text.TrimStart().StartsWith("KUNIO|", StringComparison.OrdinalIgnoreCase);

        /// <summary>Only the four room fields cross the clipboard. Names, roles and passwords are local.</summary>
        public static RoomInvite? From(NetConfig config)
        {
            string host = config.Address.Trim(), port = config.Port.Trim(), key = config.Key.Trim();
            PastedText? address = FieldPaste.Clean(FieldPaste.Address, host);
            if (host.Contains('\n') || host.Contains('\r') || address == null || address.Port != null ||
                FieldPaste.Clean(FieldPaste.Port, port)?.Value != port ||
                FieldPaste.Clean(FieldPaste.Key, key)?.Value != key) return null;
            host = address.Value;
            if (Uri.CheckHostName(host) == UriHostNameType.Unknown || host.TrimEnd('.').Equals("localhost", StringComparison.OrdinalIgnoreCase))
                return null;
            if (IPAddress.TryParse(host, out var ip))
            {
                if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
                if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any)) return null;
            }
            return new RoomInvite(config.Mednafen, host, port, key);
        }

        public const string Scheme = "kunio://join/";
        public string Link() => Scheme + Convert.ToBase64String(Utf8.GetBytes(Encode())).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        public static RoomInvite? Temporary(string address, string port, string credential)
        {
            if (!ValidCredential(credential)) return null;
            var result = From(new NetConfig { Address = address, Port = port, Key = credential });
            if (result != null) result.Ticket = true;
            return result;
        }

        internal static bool ValidCredential(string credential) => credential != null && credential.Length == 32 && IsToken(credential);

        private static bool IsToken(string text)
        {
            foreach (char c in text)
                if (!(c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-' || c == '_')) return false;
            return true;
        }

        public static bool TryOpen(string? text, out RoomInvite? invite)
        {
            invite = null;
            if (text == null || text.Length > 340) return false;
            if (!text.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase)) return TryParse(text, out invite);
            string body = text.Substring(Scheme.Length);
            if (!IsToken(body)) return false;
            try
            {
                string encoded = body.Replace('-', '+').Replace('_', '/').PadRight((body.Length + 3) / 4 * 4, '=');
                if (!TryParse(Utf8.GetString(Convert.FromBase64String(encoded)), out var parsed) ||
                    parsed == null || parsed.Link().Substring(Scheme.Length) != body) return false;
                invite = parsed;
                return true;
            }
            catch (Exception e) when (e is FormatException || e is DecoderFallbackException) { return false; }
        }

        public string Encode() => Ticket ? "KUNIO|2|T|" + Address + "|" + Port + "|" + Key : Prefix + (Mednafen ? "M" : "D") + "|" + Address + "|" + Port + "|" +
            Convert.ToBase64String(Utf8.GetBytes(Key));

        public static bool TryParse(string? text, out RoomInvite? invite)
        {
            invite = null;
            if (text == null || text.Length > Limit) return false;
            if (text.StartsWith("KUNIO|2|T|", StringComparison.Ordinal))
            {
                string[] fields = text.Split('|');
                if (fields.Length != 6) return false;
                var ticket = Temporary(fields[3], fields[4], fields[5]);
                if (ticket == null || ticket.Encode() != text) return false;
                invite = ticket;
                return true;
            }
            if (!text.StartsWith(Prefix, StringComparison.Ordinal)) return false;
            string[] parts = text.Split('|');
            if (parts.Length != 6 || (parts[2] != "D" && parts[2] != "M")) return false;
            try
            {
                string key = Utf8.GetString(Convert.FromBase64String(parts[5]));
                var parsed = From(new NetConfig { Mednafen = parts[2] == "M", Address = parts[3], Port = parts[4], Key = key });
                if (parsed == null || parsed.Encode() != text) return false;
                invite = parsed;
                return true;
            }
            catch (Exception e) when (e is FormatException || e is DecoderFallbackException) { return false; }
        }
    }
}
