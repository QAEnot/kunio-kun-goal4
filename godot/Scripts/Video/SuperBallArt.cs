using System.Collections.Generic;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Video;

/// <summary>E27.i: the match's ball art of custom supers from the registry (the mods' <c>super-art</c>, §3.6), by super key.</summary>
public static class SuperBallArt
{
    /// <summary>The art of every registry super that has art; null when none has.</summary>
    public static OwnBallArt? Build(TeamRegistry? teams)
    {
        if (teams == null) return null;
        var art = new OwnBallArt();
        foreach (SuperEntry entry in teams.Supers)
        {
            SuperArt? own;
            try { own = entry.Art; }
            catch (System.Exception e) { Godot.GD.PrintErr($"Super art {entry.StableId}: {e.Message}"); continue; }
            if (own == null) continue;
            var looks = new List<IReadOnlyList<RgbPixel>>(own.Looks.Count);
            foreach (IReadOnlyList<SuperPixel> look in own.Looks)
            {
                var pixels = new List<RgbPixel>(look.Count);
                foreach (SuperPixel p in look) pixels.Add(new RgbPixel(p.X, p.Y, p.R, p.G, p.B));
                looks.Add(pixels);
            }
            art.Set(entry.Super.Key, looks);
            if (entry.StableId != entry.Super.Key) art.Set(entry.StableId, looks);
        }
        return art.Count == 0 ? null : art;
    }
}
