using Kunio.Game.Content;

namespace Kunio.Client.Boot;

/// <summary>
/// The validated ROM of this run, in memory only: the client never copies the file into the
/// project, the export or user:// (only its path is remembered).
/// </summary>
public static class KunioSession
{
    public static ClassicRomImage? Rom { get; internal set; }

    public static string? RomPath { get; internal set; }
}
