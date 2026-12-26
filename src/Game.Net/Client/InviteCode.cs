namespace Kunio.Game.Net.Client
{
    public static class InviteCode
    {
        public const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
        public const int Length = 10;

        public static string? Normalize(string value)
        {
            value = value.Trim().ToUpperInvariant();
            if (value.Length == Length + 1 && value[5] == '-') value = value.Remove(5, 1);
            if (value.Length != Length) return null;
            foreach (char c in value) if (Alphabet.IndexOf(c) < 0) return null;
            return value.Insert(5, "-");
        }
    }
}
