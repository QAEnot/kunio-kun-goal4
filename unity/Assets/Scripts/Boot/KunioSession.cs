using Kunio.Game.Content;

namespace Kunio.Client.Boot
{
    /// <summary>
    /// The validated ROM of this run. It lives only in memory: the client never copies the file into
    /// the project, the build or the persistent data folder (only its path is remembered).
    /// </summary>
    public static class KunioSession
    {
        public static ClassicRomImage Rom { get; internal set; }

        public static string RomPath { get; internal set; }
    }
}
