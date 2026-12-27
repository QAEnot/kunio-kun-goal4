using Kunio.Client.Boot;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Video;

/// <summary>The runner chooses the kits locally or takes the server's picks.
/// Both paths apply them in the same order, before T358 takes the colour table.</summary>
internal static class MatchPlayerArt
{
    public static void Apply(PpuFrameSource source, MatchConfig config, MatchKits picks, byte[] palette)
    {
        if (KunioSession.Content?.Kits is { Count: > 0 } kits) source.UseKits(kits, palette);
        if (KunioSession.Content?.SpriteSheets is { Count: > 0 } sheets) source.UseSheets(sheets, palette);
        if (!MatchKitChoice.AllOriginal(picks)) source.SetMatchKits(picks, palette);
        if (KunioSession.SpriteImage is not { } sprites) return;
        source.UseT358Players(sprites, palette);
        // RAM side zero always represents the host's team.
        for (int side = 0; side < 2; side++)
            source.SetArtTeam(side, TeamChoice.ArtTeam(config, config.HostTeam ^ side));
    }
}
