using System;
using System.Linq;
using System.Collections.Generic;
using Kunio.Game.Core.Sprites;
using Kunio.Client.Settings;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Boot;

internal static class StadiumChoice
{
    internal static StadiumFile? Selected { get; private set; }
    internal static bool Chosen { get; private set; }
    internal static void Choose(StadiumFile? design) { Selected = design; Chosen = true; }
    internal static void Reset() { Selected = null; Chosen = false; }

    internal static StadiumSkin? Skin(StadiumFile? design, bool animate = true, int selected = -1, int slide = 0)
    {
        if (design == null) return null;
        if (design.Objects.Length == 0) return new StadiumSkin(design.Field, design.Stands, design.Colours, design.Pattern, design.Tiles);

        var field = (byte[])design.Field.Clone();
        var stands = (byte[])design.Stands.Clone();
        var font = ClientText.Font();
        var badges = new Dictionary<string, byte[]?>();
        byte[]? Badge(string team)
        {
            if (!badges.TryGetValue(team, out var badge)) badges[team] = badge = Emblem(team);
            return badge;
        }
        bool animated = animate && design.Objects.Any(o => !o.Hidden && (o.Slides is { Length: > 1 } || o.Crowd is { Enabled: true }));
        bool overlays = design.Objects.Any(o => !o.Hidden && (o.Cloth != null || o.Effect != null || o.Animation != null || (animate && o.Timeline != null)));
        var fieldOwners = animated || overlays ? new byte[field.Length] : null;
        var standOwners = animated || overlays ? new byte[stands.Length] : null;
        for (int i = 0; i < design.Objects.Length; i++)
        {
            var item = design.Objects[i];
            if (item.Hidden || item.Cloth != null || item.Effect != null || item.Animation != null || (animate && item.Timeline != null)) continue;
            item.Draw(item.Stands ? stands : field, font, Badge, item.Stands ? standOwners : fieldOwners,
                (byte)(i + 1), i == selected && item.Slides != null ? slide : 0);
        }
        var skin = new StadiumSkin(field, stands, design.Colours, design.Pattern, design.Tiles);
        if (!animated && !overlays) return skin;
        byte[]? scratch = null;
        for (int i = 0; i < design.Objects.Length; i++)
        {
            var item = design.Objects[i];
            if (item.Hidden) continue;
            var timeline = animate ? item.Timeline : null;
            byte owner = (byte)(i + 1);
            void Bind()
            {
                if (timeline != null)
                    skin.SetLayerClock(owner, (tick, trigger, elapsed) =>
                        timeline.Sample(tick, (ClipTrigger)trigger, elapsed));
            }
            if (item.Animation is { } clip)
            {
                var trigger = !animate && selected == i ? StadiumSkin.Activation.Always : (StadiumSkin.Activation)clip.Trigger;
                skin.AddAnimation(item.Stands, item.X, item.Y, item.Width, item.Height,
                    (item.Stands ? standOwners : fieldOwners)!, (byte)(i + 1), clip.Width, clip.Height,
                    clip.Frames.Select(f => f.Ticks).ToArray(), (StadiumSkin.Playback)clip.Mode, trigger,
                    index => clip.Frames[index].Pixels);
                Bind();
                continue;
            }
            if (item.Effect is { } fx)
            {
                var kind = item.Kind switch
                {
                    StadiumObjectKind.Drum => StadiumSkin.Decoration.Drum,
                    StadiumObjectKind.Smoke => StadiumSkin.Decoration.Smoke,
                    _ => StadiumSkin.Decoration.Confetti
                };
                skin.AddEffect(item.Stands, item.X, item.Y, item.Width, item.Height,
                    (item.Stands ? standOwners : fieldOwners)!, (byte)(i + 1), kind, item.Primary, item.Secondary,
                    fx.Side, fx.Speed, fx.Density, fx.GoalOnly);
                Bind();
                continue;
            }
            if (item.Cloth is { } motion)
            {
                bool flag = item.Kind == StadiumObjectKind.Flag;
                int page = i == selected ? slide : 0;
                var durations = animate && item.Slides != null ? item.Slides.Select(s => s.Seconds).ToArray() : new[] { 1 };
                skin.AddCloth(item.Stands, item.X, item.Y, item.Width, item.Height,
                    (item.Stands ? standOwners : fieldOwners)!, (byte)(i + 1), flag, motion.Amplitude, motion.Ticks,
                    durations, index => flag ? item.FlagPixels(item.ResolveBadge(Badge)) :
                        item.BannerPixels(font, animate ? index : page));
                Bind();
                continue;
            }
            if (!animate) continue;
            if (item.Crowd is { Enabled: true } crowd)
            {
                skin.AddCrowd(item.Stands, item.X, item.Y, item.Width, item.Height,
                    (item.Stands ? standOwners : fieldOwners)!, (byte)(i + 1), crowd.Side, crowd.Wave,
                    crowd.Reactions.Select(clip => clip.Select(f => f.Ticks).ToArray()).ToArray(),
                    (r, f) => item.FanPixels(crowd.Reactions[r][f]), moving: timeline != null);
                Bind();
                continue;
            }
            if (timeline != null)
            {
                // Capture only the layer's pixels. Its original location must stay transparent when it moves.
                byte[] Page(int page)
                {
                    if (item.Kind == StadiumObjectKind.Banner) return item.BannerPixels(font, page);
                    scratch ??= new byte[StadiumSkin.PitchSize];
                    Array.Clear(scratch);
                    (item with { X = 0, Y = 0, Stands = false }).Draw(scratch, font, Badge);
                    byte[] pixels = new byte[item.Width * item.Height];
                    for (int row = 0; row < item.Height; row++)
                        Array.Copy(scratch, row * StadiumFile.PitchWidth, pixels, row * item.Width, item.Width);
                    return pixels;
                }
                skin.AddMovingPicture(item.Stands, item.X, item.Y, item.Width, item.Height,
                    (item.Stands ? standOwners : fieldOwners)!, owner,
                    item.Slides?.Select(s => s.Seconds).ToArray() ?? [1], Page);
                Bind();
                continue;
            }
            if (item.Slides is not { Length: > 1 } pages) continue;
            skin.AddBoard(item.Stands, item.X, item.Y, item.Width, item.Height,
                (item.Stands ? standOwners : fieldOwners)!, (byte)(i + 1),
                pages.Select(s => s.Seconds).ToArray(), index => item.BannerPixels(font, index));
        }
        if (overlays) skin.ShowCloth(0);
        return skin;
    }

    // Use slot zero for transparency so black outlines survive conversion to the NES palette.
    internal static byte[]? Emblem(string id)
    {
        if (KunioSession.Content?.Teams.Find(id) is not { } entry || KunioSession.SpriteImage is not { } image ||
            KunioSession.Palette is not { } palette) return null;
        int team = KunioSession.ArtTeam(entry);
        if (team < 0) team = entry.ClassicIndex;
        var pixels = new byte[T358SpriteImage.EmblemSize * T358SpriteImage.EmblemSize];
        var rgb = new byte[16 * 3];
        if (image.Art(team) is { } art)
        {
            art.Emblem.CopyTo(pixels, 0);
            art.BadgeLayers.Overlay(pixels);
            art.EmblemColours.CopyTo(rgb, 9);
        }
        else if (!image.EmblemSlots(team, pixels, rgb.AsSpan(9))) return null;
        if (!image.StageColour(0x31, rgb.AsSpan(3, 3)) || !image.StageColour(0x32, rgb.AsSpan(6, 3))) return null;
        var colours = new byte[16];
        for (int i = 1; i < 16; i++)
            colours[i] = Nearest(palette, rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2]);
        for (int i = 0; i < pixels.Length; i++) pixels[i] = colours[pixels[i]];
        return pixels;
    }

    internal static byte Nearest(byte[] palette, byte red, byte green, byte blue)
    {
        int best = int.MaxValue;
        byte ink = 0;
        for (int k = 0; k < 64; k++)
        {
            int r = red - palette[k * 3], g = green - palette[k * 3 + 1], b = blue - palette[k * 3 + 2];
            int distance = r * r + g * g + b * b;
            if (distance >= best) continue;
            best = distance;
            ink = (byte)(k + 1);
            if (distance == 0) break;
        }
        return ink;
    }

    internal static string Home(MatchConfig config, int[]? netTeams = null)
    {
        int team = config.HostTeam;
        if (netTeams == null && TeamChoice.Id(config, team) is { } id) return id;
        int index = netTeams?[team] is >= MatchConfig.TeamCount ? netTeams[team] : config.Team(team);
        return KunioSession.Content?.Teams.Entries.ElementAtOrDefault(index)?.StableId ?? "";
    }
}
