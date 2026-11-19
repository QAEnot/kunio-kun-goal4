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

    /// <summary>
    /// Development only (debug builds): the 2048-byte RAM of a Mesen capture start state to run the match from, until
    /// matches start from the menus (epic E3).
    /// </summary>
    public static byte[]? StartState { get; internal set; }

    /// <summary>Headless smoke run of the match scene (<c>--smoke-capture</c>): seconds to run, then quit; 0 = normal.</summary>
    public static double SmokeMatchSeconds { get; internal set; }

    /// <summary>Headless smoke (<c>--smoke-input</c>): hold Right on pad 0 by a synthetic key event and check the player moves.</summary>
    public static bool SmokeInput { get; internal set; }
}
