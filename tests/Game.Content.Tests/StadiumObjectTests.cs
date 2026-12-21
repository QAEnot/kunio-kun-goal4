using System.Text.Json.Nodes;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Sprites;

namespace Kunio.Game.Content.Tests;

public sealed class StadiumObjectTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("stadium-parts-");
    private static readonly StadiumObject Sign = new(StadiumObjectKind.Banner, true, 0, 144, 256, 48, 2, 3, Text: "ВПЕРЁД!");
    [Fact]
    public void PortableGroupPreservesEventsBadgesAndIndependentLayerCopies()
    {
        var clip = StadiumAnimationExamples.Photographer() with { Mode = ClipMode.PingPong, Trigger = ClipTrigger.AwayGoal };
        var camera = Sign with { Kind = StadiumObjectKind.Animation, X = 24, Y = 40, Animation = clip, Name = "Camera" };
        var flag = Sign with { Kind = StadiumObjectKind.Flag, Team = "custom/blue", Cloth = new(7, 3) };
        var fans = Sign with { Kind = StadiumObjectKind.Fans, Crowd = StadiumCrowd.Default() with { Side = 1 } };
        var board = Sign with { Slides = [new StadiumSlide("First", 3), new StadiumSlide("Second", 7)] };
        var source = new StadiumObjectLibrary(_root.FullName);
        var badge = Enumerable.Repeat((byte)2, T358SpriteImage.EmblemSize * T358SpriteImage.EmblemSize).ToArray();
        source.AddLayers("Visitors", [camera, flag, fans, board], _ => badge);
        var entry = source.Entries.Single();
        string file = Path.Combine(_root.FullName, "supporters.object.json");
        source.Export(file, entry, _ => throw new Exception("Badge should already be embedded"));
        var dest = Path.Combine(_root.FullName, "other");
        var target = new StadiumObjectLibrary(dest);
        var id = target.Import(file);
        string managed = Path.Combine(dest, "Stadiums", "Objects", $"{id:N}.object.json");
        Assert.Throws<InvalidDataException>(() => target.Export(managed, entry, _ => null));
        Assert.NotEqual(id, entry.Id);
        var second = target.Import(file);
        Assert.Equal("Visitors (2)", target.Entries.Single(p => p.Id == second).Name);
        Assert.Throws<InvalidDataException>(() => target.Rename(second, "VISITORS"));
        target.Rename(second, "Other");
        var saved = new StadiumObjectLibrary(dest).Entries.Single(p => p.Id == id);
        var placed = saved.PlaceAll(true, "New group");
        Assert.All(placed, o => Assert.True(o.Group == "New group" && !o.Hidden && !o.Locked));
        Assert.Equal((24, 40), (placed[0].X, placed[0].Y));
        Assert.Equal(clip.Trigger, placed[0].Animation!.Trigger);
        Assert.Equal(clip.Mode, placed[0].Animation!.Mode);
        Assert.Equal(clip.Frames.Select(f => f.Ticks), placed[0].Animation!.Frames.Select(f => f.Ticks));
        Assert.Equal(badge, placed[1].ResolveBadge(_ => null));
        Assert.Equal(flag.Cloth, placed[1].Cloth);
        Assert.Equal(1, placed[2].Crowd!.Side);
        Assert.Equal(7, placed[3].Slides![1].Seconds);
        placed[2].Crowd!.Reactions[0][0] = new FanFrame(FanPose.Jump, 2);
        placed[3].Slides![1] = new StadiumSlide("Edit");
        target.Remove(id);
        var next = saved.PlaceAll(false, "Pitch");
        Assert.Equal(24, next[2].Crowd!.Reactions[0][0].Ticks);
        Assert.Equal("Second", next[3].Slides![1].Text);
        Assert.Equal(24, next[0].X - next[1].X);
        Assert.Equal(104, next[1].Y - next[0].Y);
        new StadiumLibrary(dest).Save(new StadiumFile { Name = "Other ground", Objects = next });
        Assert.Equal(4, new StadiumLibrary(dest).Designs.Single().Objects.Length);
    }

    [Fact]
    public void FullPitchGroupFitsStandsAndReusedNamesStayWithinLimit()
    {
        var lib = new StadiumObjectLibrary(_root.FullName);
        var a = Sign with { Stands = false, X = 0, Y = 0 };
        lib.AddLayers(new string('a', 60), [a, a with { X = 768, Y = 320 }]);
        var p = lib.Entries.Single();
        var group = p.PlaceAll(true, "Group");
        Assert.Equal(128, group[0].Width);
        Assert.Equal(512, group[1].X + group[1].Width);
        new StadiumLibrary(_root.FullName).Save(new StadiumFile { Name = "Reduced", Objects = group });
        string file = Path.Combine(_root.FullName, "single.object.json");
        lib.Export(file, p, _ => null);
        var id = lib.Import(file);
        Assert.Equal(new string('a', 56) + " (2)", lib.Entries.Single(e => e.Id == id).Name);
    }

    [Fact]
    public void PortablePresetRejectsInvalidLayersBeforeChangingLibrary()
    {
        var lib = new StadiumObjectLibrary(_root.FullName);
        string file = Path.Combine(_root.FullName, "bad.object.json");
        var p = new StadiumPreset(Guid.NewGuid(), "Original", Sign);
        foreach (var extra in new StadiumObject[][] { [null!], [Sign with { Stands = false }],
                     [Sign with { Width = 0 }], Enumerable.Repeat(Sign, StadiumFile.MaxObjects).ToArray() })
        {
            File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(p with { Extra = extra }));
            Assert.Throws<InvalidDataException>(() => lib.Import(file));
        }
        using (var stream = File.Create(file)) stream.SetLength(35 * 1024 * 1024);
        Assert.Throws<InvalidDataException>(() => lib.Import(file));
        Assert.Throws<InvalidDataException>(() => lib.Export(file, p with
            { Item = Sign with { Kind = StadiumObjectKind.Emblem, Team = "custom/unknown" } }, _ => null));
        Assert.Empty(lib.Entries);
        Assert.Empty(new StadiumObjectLibrary(_root.FullName).Entries);
    }

    [Fact]
    public void TimelineUsesLocalTicksAndChoosesTheMostSpecificReaction()
    {
        var track = new StadiumTimeline(60, [
            new(ClipTrigger.Always, 3, 10, [new(4, -8, 4), new(8, 4, -8)]),
            new(ClipTrigger.Goal, 0, 4, [new(0, 12, 0)]),
            new(ClipTrigger.AwayGoal, 4, 6, [new(0, 1, 2)]),
            new(ClipTrigger.AwayGoal, 11, 6, [new(0, 2, 1)])]);
        Assert.True(track.Valid());
        Assert.Null(track.Sample(2, ClipTrigger.Always, 0));
        Assert.Equal((2, -4, 2), track.Sample(65, ClipTrigger.Always, 0)!.Value);
        Assert.Equal((6, -2, -2), track.Sample(9, ClipTrigger.Miss, 2)!.Value);
        Assert.Equal((9, 4, -8), track.Sample(12, ClipTrigger.HomeGoal, 120)!.Value);
        Assert.Null(track.Sample(13, ClipTrigger.Always, 0));
        Assert.Equal((1, 12, 0), track.Sample(5, ClipTrigger.HomeGoal, 1)!.Value);
        Assert.Null(track.Sample(5, ClipTrigger.AwayGoal, 1));
        Assert.Equal((0, 1, 2), track.Sample(5, ClipTrigger.AwayGoal, 4)!.Value);
        Assert.Null(track.Sample(5, ClipTrigger.AwayGoal, 10));
        Assert.Equal((0, 2, 1), track.Sample(5, ClipTrigger.AwayGoal, 11)!.Value);
    }

    [Fact]
    public void TimelineSurvivesUndoObjectAndArchiveTransfer()
    {
        var keys = new StadiumKey[] { new(0, 32, -8), new(4, 40, 4) };
        var layer = Sign with { X = 0, Y = 0, Stands = false, Width = 1024, Timeline = new(30, [
            new(ClipTrigger.Victory, 10, 20, keys)]) };
        var file = new StadiumFile { Name = "End", Objects = [layer] };
        var copy = file.Copy();
        var library = new StadiumObjectLibrary(_root.FullName);
        library.Add("Banner", layer);
        var zip = Path.Combine(_root.FullName, "stage.zip");
        StadiumArchive.Export(zip, file, new MusicLibrary(_root.FullName), _ => null);
        keys[0] = new(0, 0, 0);
        Assert.Equal(32, copy.Objects[0].Timeline!.Segments[0].Keys[0].X);
        Assert.Equal(32, StadiumArchive.Read(zip).Preview().Objects[0].Timeline!.Segments[0].Keys[0].X);
        var pasted = new StadiumObjectLibrary(_root.FullName).Entries.Single().Place(true);
        Assert.Equal((0, 16, -4), pasted.Timeline!.Sample(0, ClipTrigger.Victory, 10)!.Value);
    }

    [Fact]
    public void RejectsOverlapsOutOfBoundsAndDuplicateKeys()
    {
        var segment = new StadiumSegment(ClipTrigger.Goal, 10, 30, [new(0, 2, 1)]);
        var lib = new StadiumObjectLibrary(_root.FullName);
        foreach (var invalid in new StadiumSegment[][] { [null!], [segment, segment], [segment with { Start = 91 }],
            [segment with { Length = 0 }], [segment with { Keys = [new(30, 0, 0)] }],
            [segment with { Keys = [new(4, 0, 0), new(4, 0, 0)] }], [segment with { Keys = [new(0, 1025, 0)] }],
            [segment with { Keys = [null!] }], [segment with { Trigger = (ClipTrigger)77 }] })
            Assert.Throws<InvalidDataException>(() => lib.Add("Bad", Sign with { Timeline = new(100, invalid) }));
        Assert.Empty(lib.Entries);
    }

    public void Dispose() => _root.Delete(true);

    [Fact]
    public void AnimationSheetIsRowMajorAndIndependentAcrossSaves()
    {
        byte[] source = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15];
        var clip = StadiumAnimation.FromSheet(4, 4, source, 2, 2, 9) with { Mode = ClipMode.PingPong, Trigger = ClipTrigger.HomeGoal };
        Assert.Equal(new byte[] { 0, 1, 4, 5 }, clip.Frames[0].Pixels.ToArray());
        Assert.Equal(new byte[] { 10, 11, 14, 15 }, clip.Frames[3].Pixels.ToArray());
        Assert.Equal(source, clip.Sheet(2));
        var item = Sign with { Kind = StadiumObjectKind.Animation, Animation = clip, Name = "Flash", Hidden = true,
            Locked = true, Group = "Press" };
        var file = new StadiumFile { Name = "Ground", Objects = [item, item with { X = 256 }] };
        var backup = file.Copy();
        var library = new StadiumLibrary(_root.FullName);
        library.Save(file);
        new StadiumObjectLibrary(_root.FullName).Add("Camera", item);
        source[0] = 4;
        clip.Frames[0] = clip.Frames[2];
        var saved = new StadiumLibrary(_root.FullName).Designs.Single().Objects[0];
        Assert.Equal(0, saved.Animation!.Frames[0].Pixels.Span[0]);
        Assert.Equal(0, backup.Objects[0].Animation!.Frames[0].Pixels.Span[0]);
        Assert.Equal(ClipMode.PingPong, saved.Animation.Mode);
        Assert.Equal(ClipTrigger.HomeGoal, saved.Animation.Trigger);
        Assert.True(saved.Locked && saved.Hidden);
        Assert.Equal("Press", saved.Group);
        var placed = new StadiumObjectLibrary(_root.FullName).Entries.Single().Place(false);
        Assert.Null(placed.Group);
        Assert.False(placed.Stands || placed.Hidden || placed.Locked);
        Assert.Equal(9, placed.Animation!.Frames[0].Ticks);
        Assert.Equal("Flash", placed.Name);
    }

    [Fact]
    public void InvalidClipsAndLayerMetadataCannotOverwriteValidStadium()
    {
        Assert.Throws<InvalidDataException>(() => new StadiumCel(0, new byte[1]));
        Assert.Throws<InvalidDataException>(() => new StadiumCel(601, new byte[1]));
        Assert.Throws<InvalidDataException>(() => new StadiumCel(1, new byte[] { 65 }));
        Assert.Throws<InvalidDataException>(() => StadiumAnimation.FromSheet(3, 4, new byte[12], 2, 2, 1));
        Assert.False(StadiumAnimation.Fits(256, 192, 8));
        Assert.True(StadiumAnimation.Fits(64, 64, 32));
        var clip = StadiumAnimation.FromSheet(2, 2, new byte[4], 1, 1, 1);
        var anim = Sign with { Kind = StadiumObjectKind.Animation, Animation = clip };
        var valid = new StadiumFile { Name = "Test", Objects = [anim] };
        var lib = new StadiumLibrary(_root.FullName);
        lib.Save(valid);
        foreach (var bad in new[] { Sign with { Animation = clip }, anim with { Animation = null },
            anim with { Group = " " }, anim with { Name = "bad\nname" },
            anim with { Animation = clip with { Mode = (ClipMode)100 } },
            anim with { Animation = clip with { Trigger = (ClipTrigger)100 } },
            anim with { Animation = clip with { Width = 4 } },
            anim with { Animation = clip with { Frames = [null!] } },
            anim with { Animation = clip with { Frames = [] } },
            anim with { Animation = clip with { Frames = Enumerable.Repeat(clip.Frames[0], 33).ToArray() } } })
            Assert.Throws<InvalidDataException>(() => lib.Save(valid with { Objects = [bad] }));
        Assert.Single(new StadiumLibrary(_root.FullName).Designs);
    }

    [Fact]
    public void GroupsKeepMapSlotsOrderBoundariesAndLocks()
    {
        var a = Sign with { X = 0, Width = 20, Group = "A" };
        var b = a with { X = 32, Group = "B" };
        StadiumObject[] items = [a, a with { Stands = false }, a with { X = 485 }, b, b with { X = 100 }];
        var members = StadiumLayers.Members(items, 2);
        Assert.Equal(new[] { 0, 2 }, members);
        Assert.Equal((7, 48), StadiumLayers.ClampMove(items, members, 30, 240));
        Assert.Equal((0, -144), StadiumLayers.ClampMove(items, members, -20, -160));
        Assert.Equal(new[] { 3, 1, 4, 0, 2 }, StadiumLayers.Order(items, 0, 1));
        Assert.Equal(new[] { 3, 1, 4, 0, 2 }, StadiumLayers.Order(items, 4, -1));
        Assert.Null(StadiumLayers.Order(items, 2, -1));
        items[2] = items[2] with { Locked = true };
        Assert.Null(StadiumLayers.Order(items, 0, 1));
        Assert.Equal((0, 0), StadiumLayers.ClampMove(items, members, 1, 1));
        var lib = new StadiumLibrary(_root.FullName);
        Assert.Throws<InvalidDataException>(() => lib.Save(new StadiumFile { Name = "Mixed lock", Objects = items }));
        Assert.Throws<InvalidDataException>(() => lib.Save(new StadiumFile { Name = "Split", Objects = [a, b, a] }));
        var free = items.Select(o => o with { Group = null, Locked = false }).ToArray();
        Assert.Equal(new[] { 2, 1, 0, 3, 4 }, StadiumLayers.GroupOrder(free, [3, 0]));
        Assert.Null(StadiumLayers.GroupOrder(free, [0, 1]));
        free[2] = free[2] with { Locked = true };
        Assert.Null(StadiumLayers.GroupOrder(free, [0, 3]));
        Assert.False((new StadiumFile { Objects = [a with { Hidden = true, Kind = StadiumObjectKind.Drum, Effect = new() }] }).Sound.Enabled);
    }

    [Fact]
    public void StadiumSoundIsLocalAndLevelsSurviveSaving()
    {
        var library = new StadiumLibrary(_root.FullName);
        var original = new StadiumFile { Name = "Quiet" };
        Assert.False(original.Sound.Enabled);
        var drum = Sign with { Kind = StadiumObjectKind.Drum, Effect = new() };
        var animated = original with { Objects = [drum] };
        Assert.True(animated.Sound.Enabled);
        var fans = Sign with { Kind = StadiumObjectKind.Fans, Crowd = StadiumCrowd.Default() };
        Assert.True((original with { Objects = [fans] }).Sound.Enabled);
        var muted = animated with { Ambience = new(false, 37, 0, 100) };
        library.Save(muted);
        Assert.Equal(muted.Sound, new StadiumLibrary(_root.FullName).Designs.Single().Sound);
        foreach (var value in new[] { new StadiumAmbience(Crowd: 101), new StadiumAmbience(Chant: -1),
            new StadiumAmbience(Drum: 256) })
            Assert.Throws<InvalidDataException>(() => library.Save(muted with { Ambience = value }));
    }

    [Fact]
    public void ObjectPresetsAreIsolatedAcrossFilesCopiesAndLayers()
    {
        var lib = new StadiumObjectLibrary(_root.FullName);
        var board = Sign with { Slides = [new StadiumSlide("First")] };
        var id = lib.Add("  Banner ", board);
        board.Slides![0] = new StadiumSlide("Edit");
        Assert.Throws<InvalidDataException>(() => lib.Add("banner", board));
        Assert.Throws<InvalidDataException>(() => lib.Add(" ", board));
        Assert.Equal("First", lib.Entries.Single().Item.Slides![0].Text);
        File.WriteAllText(Path.Combine(_root.FullName, "Stadiums", "Objects", "broken.object.json"), "{");
        var reload = new StadiumObjectLibrary(_root.FullName);
        Assert.Single(reload.Errors);
        var preset = Assert.Single(reload.Entries);
        Assert.Equal(id, preset.Id);
        Assert.Equal("Banner", preset.Name);
        var pitch = preset.Place(false);
        Assert.False(pitch.Stands);
        Assert.Equal((384, 0), (pitch.X, pitch.Y));
        pitch.Slides![0] = new StadiumSlide("Edited");
        reload.Remove(id);
        Assert.Empty(new StadiumObjectLibrary(_root.FullName).Entries);
        Assert.Equal("First", preset.Place(true).Slides![0].Text);
        Assert.Equal(144, preset.Place(true).Y);
        var huge = Sign with { Stands = false, X = 0, Y = 0, Width = 1024, Height = 368 };
        var resized = (preset with { Item = huge }).Place(true);
        Assert.Equal((0, 0, 512, 240), (resized.X, resized.Y, resized.Width, resized.Height));
        lib.Add("Smaller", resized);
        var logo = huge with { Kind = StadiumObjectKind.Picture, Height = 128,
            Picture = new StadiumPicture(1024, 128, Enumerable.Repeat((byte)2, 1024 * 128).ToArray()) };
        var fitted = (preset with { Item = logo }).Place(true);
        Assert.Equal((512, 64), (fitted.Width, fitted.Height));
        Assert.Equal((512, 64), (fitted.Picture!.Width, fitted.Picture.Height));
        lib.Add("Logo", fitted);
    }

    [Fact]
    public void EffectParametersRoundTripAndInvalidCombinationsFail()
    {
        var lib = new StadiumLibrary(_root.FullName);
        var smoke = Sign with { Kind = StadiumObjectKind.Smoke, Effect = new(1, 10, 7, true) };
        var drum = Sign with { Kind = StadiumObjectKind.Drum, Effect = new() };
        var confetti = Sign with { Kind = StadiumObjectKind.Confetti, Effect = new(0, 1, 10) };
        var file = new StadiumFile { Name = "Effects", Objects = [smoke, drum, confetti] };
        lib.Save(file);
        Assert.Equal(file.Objects, new StadiumLibrary(_root.FullName).Designs.Single().Objects);
        foreach (var invalid in new[] { Sign with { Effect = new() }, smoke with { Effect = null },
            drum with { Effect = new(2) }, confetti with { Effect = new(-2) }, smoke with { Effect = new(Speed: 0) },
            smoke with { Effect = new(Density: 11) }, confetti with { Effect = new(GoalOnly: true) },
            drum with { Cloth = new() }, smoke with { Crowd = StadiumCrowd.Default() } })
            Assert.Throws<InvalidDataException>(() => lib.Save(file with { Objects = [invalid] }));
    }

    [Fact]
    public void FanSheetGridPreservesOrderDurationAndEditableInk()
    {
        var crowd = StadiumCrowd.Default();
        var fan = Sign with { Kind = StadiumObjectKind.Fans, Crowd = crowd };
        var pixels = new byte[24 * 28];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = (byte)(11 + i / (24 * 14) * 2 + i % 24 / 12);
        pixels[1] = 0;
        var clip = fan.ReadFanSheet(2, new StadiumPicture(24, 28, pixels));
        Assert.Equal(new[] { 9, 22, 16, 8 }, clip.Select(f => f.Ticks));
        Assert.Equal(new byte[] { 11, 12, 13, 14 }, clip.Select(f => fan.FanPixels(f)[0]));
        Assert.Equal(0x10, fan.FanPixels(clip[0])[1]);
        var brush = new byte[168];
        brush[0] = 0x31;
        clip[1] = clip[1] with { Paint = new StadiumPicture(12, 14, brush) };
        crowd.Reactions[2] = clip;
        var library = new StadiumLibrary(_root.FullName);
        library.Save(new StadiumFile { Name = "Sheet", Objects = [fan] });
        var loaded = Assert.Single(new StadiumLibrary(_root.FullName).Designs).Objects[0];
        var sheet = loaded.FanSheet(2);
        Assert.Equal((48, 14), (sheet.Width, sheet.Height));
        Assert.Equal(0x31, sheet.Pixels.Span[12]);
        Assert.Equal(12, loaded.Crowd!.Reactions[2][1].Source!.Pixels.Span[0]);
        Assert.Equal(13, sheet.Pixels.Span[24]);
    }

    [Fact]
    public void FanSheetRejectsPartialOversizedAndEmptyCells()
    {
        var fan = Sign with { Kind = StadiumObjectKind.Fans, Crowd = StadiumCrowd.Default() };
        foreach (var (w, h) in new[] { (13, 14), (12, 13), (12, 14 * 13), (24, 14) })
        {
            var pixels = new byte[w * h];
            pixels[0] = 1;
            Assert.Throws<InvalidDataException>(() => fan.ReadFanSheet(0, new StadiumPicture(w, h, pixels)));
        }
        Assert.Equal(4, fan.Crowd.Reactions[0].Length);
    }

    [Fact]
    public void FlagSourceAndClothSettingsRoundTrip()
    {
        var banner = Sign with { Cloth = new StadiumCloth(1, 12) };
        var flag = banner with { Kind = StadiumObjectKind.Flag, Width = 48, Team = "classic/brazil" };
        var badge = Enumerable.Repeat((byte)31, T358SpriteImage.EmblemSize * T358SpriteImage.EmblemSize).ToArray();
        var source = flag.FlagPixels(badge);
        Assert.Contains((byte)31, source);
        Assert.Equal(0x31, source[^48]);
        Assert.Equal(0, source[^1]);
        var lib = new StadiumLibrary(_root.FullName);
        var file = new StadiumFile { Name = "Cloth", Objects = [flag, banner] };
        lib.Save(file);
        Assert.Equal(file.Objects, Assert.Single(new StadiumLibrary(_root.FullName).Designs).Objects);
        foreach (var invalid in new[] { banner with { Cloth = new StadiumCloth(0, 1) },
            banner with { Cloth = new StadiumCloth(12, 13) }, flag with { Kind = StadiumObjectKind.Fans } })
            Assert.Throws<InvalidDataException>(() => lib.Save(file with { Objects = [invalid] }));
    }

    [Fact]
    public void CrowdPosesAreDistinctAndCopyPaintSurvivesReload()
    {
        var config = StadiumCrowd.Default();
        var item = Sign with { Kind = StadiumObjectKind.Fans, Crowd = config, Primary = 0x13, Secondary = 0x31 };
        var sprites = Enum.GetValues<FanPose>().Select(p => item.FanPixels(new FanFrame(p, 8))).ToArray();
        Assert.Equal(8, sprites.Select(s => Convert.ToBase64String(s)).Distinct().Count());
        Assert.All(sprites, s => Assert.All(s, ink => Assert.InRange(ink, (byte)1, (byte)64)));
        var pixels = new byte[168];
        pixels[3] = 0x24;
        config.Reactions[1][1] = new FanFrame(FanPose.Jump, 30, new StadiumPicture(12, 14, pixels));
        var file = new StadiumFile { Name = "Fans", Objects = [item] };
        var lib = new StadiumLibrary(_root.FullName);
        lib.Save(file);
        file.Copy().Objects[0].Crowd!.Reactions[1][1] = new FanFrame(FanPose.Rest, 12);
        Assert.Equal(30, config.Reactions[1][1].Ticks);
        var saved = Assert.Single(new StadiumLibrary(_root.FullName).Designs).Objects[0];
        var frame = saved.Crowd!.Reactions[1][1];
        Assert.Equal(30, frame.Ticks);
        Assert.Equal(0x24, saved.FanPixels(frame)[171]);
        Assert.Equal(0x24, saved.FanPixels(frame)[3]);
    }

    [Fact]
    public void RejectsWrongCrowdShapeTimingOrObject()
    {
        var lib = new StadiumLibrary(_root.FullName);
        var crowd = StadiumCrowd.Default();
        var fan = Sign with { Kind = StadiumObjectKind.Fans, Crowd = crowd };
        void Reject(StadiumObject item) => Assert.Throws<InvalidDataException>(() =>
            lib.Save(new StadiumFile { Name = "Test", Objects = [item] }));
        Reject(Sign with { Crowd = crowd });
        Reject(fan with { Crowd = crowd with { Side = 2 } });
        Reject(fan with { Crowd = crowd with { Reactions = [] } });
        crowd.Reactions[0] = [];
        Reject(fan);
        crowd.Reactions[0] = [new FanFrame(FanPose.Cheer, 0)];
        Reject(fan);
        crowd.Reactions[0] = [new FanFrame(FanPose.Cheer, 10, new StadiumPicture(1, 1, new byte[] { 1 }))];
        Reject(fan);
        crowd.Reactions[0] = Enumerable.Repeat(new FanFrame(FanPose.Jump, 4), 13).ToArray();
        Reject(fan);
    }

    [Fact]
    public void OldDesignRemainsEditableAndObjectsSurviveCopyAndReload()
    {
        var lib = new StadiumLibrary(_root.FullName);
        lib.Save(new StadiumFile { Name = "Pitch" });
        string path = Directory.GetFiles(_root.FullName, "*.stadium.json", SearchOption.AllDirectories).Single();
        var legacy = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        legacy.Remove("Objects");
        File.WriteAllText(path, legacy.ToJsonString());
        lib = new StadiumLibrary(_root.FullName);
        var file = Assert.Single(lib.Designs);
        Assert.Empty(file.Objects);
        file = file with { Objects = [Sign, Sign with { Kind = StadiumObjectKind.Flag, X = 256 }] };
        lib.Save(file);
        var copy = file.Copy();
        copy.Objects[0] = Sign with { X = 64 };
        Assert.Equal(Sign, file.Objects[0]);
        Assert.Equal(file.Objects, Assert.Single(new StadiumLibrary(_root.FullName).Designs).Objects);
    }

    [Fact]
    public void PictureKeepsTransparencyAndScalesFromItsOwnSource()
    {
        byte[] source = [0, 64, 15, 2, 1, 0];
        var item = Sign with { Kind = StadiumObjectKind.Picture, Width = 6, Height = 4,
            Picture = new StadiumPicture(3, 2, source) };
        Array.Clear(source);
        var layer = new byte[StadiumFile.StandWidth * StadiumFile.StandHeight];
        Array.Fill(layer, (byte)9);
        item.Draw(layer, PixelFont.Create(), _ => throw new InvalidOperationException());
        int top = item.Y * StadiumFile.StandWidth;
        Assert.Equal(new byte[] { 9, 9, 64, 64, 15, 15 }, layer.AsSpan(top, 6).ToArray());
        Assert.Equal(new byte[] { 2, 2, 1, 1, 9, 9 }, layer.AsSpan(top + 3 * StadiumFile.StandWidth, 6).ToArray());
        var small = item with { Width = 1, Height = 1, X = StadiumFile.StandWidth - 1 };
        small.Draw(layer, PixelFont.Create(), _ => null);
        Assert.Equal(1, layer[top + small.X]);
    }

    [Fact]
    public void LargeEmbeddedPictureRoundTripsWithoutAnExternalFile()
    {
        var pixels = new byte[StadiumFile.PitchWidth * StadiumFile.PitchHeight];
        pixels[^1] = 4;
        var item = Sign with { Kind = StadiumObjectKind.Picture, Stands = false,
            Picture = new StadiumPicture(StadiumFile.PitchWidth, StadiumFile.PitchHeight, pixels) };
        var file = new StadiumFile { Name = "Large", Objects = [item, item with { X = 100 }] };
        var lib = new StadiumLibrary(_root.FullName);
        lib.Save(file);
        Assert.Single(Directory.GetFiles(_root.FullName, "*", SearchOption.AllDirectories));
        var loaded = Assert.Single(new StadiumLibrary(_root.FullName).Designs);
        Assert.Equal(pixels, loaded.Objects[0].Picture!.Pixels.ToArray());
        Assert.Equal(100, loaded.Objects[1].X);
        Assert.Equal(4, loaded.Objects[1].Picture!.Pixels.Span[^1]);
    }

    [Fact]
    public void BrokenEmbeddedDataIsReportedAndOtherDesignsStillLoad()
    {
        var lib = new StadiumLibrary(_root.FullName);
        var item = Sign with { Kind = StadiumObjectKind.Picture, Picture = new StadiumPicture(1, 1, new byte[] { 1 }) };
        lib.Save(new StadiumFile { Name = "Broken", Objects = [item] });
        string path = Directory.GetFiles(_root.FullName, "*.stadium.json", SearchOption.AllDirectories).Single();
        var json = JsonNode.Parse(File.ReadAllText(path))!;
        json["Objects"]![0]!["Picture"]!["Pixels"] = Convert.ToBase64String(new byte[] { 65 });
        File.WriteAllText(path, json.ToJsonString());
        lib.Save(new StadiumFile { Name = "Good" });
        var loaded = new StadiumLibrary(_root.FullName);
        Assert.Single(loaded.Errors);
        Assert.Equal("Good", Assert.Single(loaded.Designs).Name);
    }

    [Fact]
    public void InvalidPicturesAreRejectedBeforeSaving()
    {
        Assert.Throws<InvalidDataException>(() => new StadiumPicture(1, 1, new byte[] { 0 }));
        Assert.Throws<InvalidDataException>(() => new StadiumPicture(3, 2, new byte[] { 1 }));
        Assert.Throws<InvalidDataException>(() => new StadiumPicture(int.MaxValue, 2, new byte[] { 1 }));
        var lib = new StadiumLibrary(_root.FullName);
        var file = new StadiumFile { Name = "Bad" };
        Assert.Throws<InvalidDataException>(() => lib.Save(file with { Objects = [Sign with { Kind = StadiumObjectKind.Picture }] }));
        var picture = new StadiumPicture(1, 1, new byte[] { 64 });
        Assert.Throws<InvalidDataException>(() => lib.Save(file with { Objects = [Sign with { Picture = picture }] }));
    }

    [Fact]
    public void TimedBoardsRoundTripWithoutChangingLegacyBanners()
    {
        var font = PixelFont.Create();
        var picture = new StadiumPicture(3, 1, new byte[] { 0, 64, 0 });
        var sign = Sign with { Slides = [new(Sign.Text, 1), new("", 60, picture), new("ABC", 3)] };
        var file = new StadiumFile { Name = "Rotation", Objects = [Sign, sign] };
        var copy = file.Copy();
        copy.Objects[1].Slides![1] = new("Changed");
        var library = new StadiumLibrary(_root.FullName);
        library.Save(file);
        var saved = Assert.Single(new StadiumLibrary(_root.FullName).Designs).Objects;
        Assert.Null(saved[0].Slides);
        Assert.Equal(Sign.BannerPixels(font, 0), saved[1].BannerPixels(font, 0));
        Assert.Equal(new[] { 1, 60, 3 }, saved[1].Slides!.Select(s => s.Seconds));
        var pixels = saved[1].BannerPixels(font, 1);
        Assert.Equal(64, pixels[24 * Sign.Width + 128]);
        Assert.Equal(Sign.Primary, pixels[24 * Sign.Width + 72]);
        Assert.Equal(Sign.Secondary, pixels[0]);
    }

    [Fact]
    public void InvalidSlidesDoNotReplaceAValidFile()
    {
        var lib = new StadiumLibrary(_root.FullName);
        var file = new StadiumFile { Name = "Safe", Objects = [Sign] };
        lib.Save(file);
        var picture = new StadiumPicture(1, 1, new byte[] { 2 });
        foreach (var item in new[]
        {
            Sign with { Slides = [] },
            Sign with { Slides = [null!] },
            Sign with { Slides = [new("No", 0)] },
            Sign with { Slides = [new("No", 61)] },
            Sign with { Slides = [new("No", Picture: picture)] },
            Sign with { Slides = [new(new string('x', 33))] },
            Sign with { Kind = StadiumObjectKind.Fans, Slides = [new("No")] },
            Sign with { Slides = Enumerable.Repeat(new StadiumSlide("No"), StadiumSlide.Limit + 1).ToArray() }
        })
            Assert.Throws<InvalidDataException>(() => lib.Save(file with { Objects = [item] }));
        Assert.Null(Assert.Single(new StadiumLibrary(_root.FullName).Designs).Objects[0].Slides);
    }

    [Fact]
    public void OnlyOpaquePixelsTakeOwnershipFromABoard()
    {
        var layer = new byte[StadiumFile.StandWidth * StadiumFile.StandHeight];
        var owners = new byte[layer.Length];
        var font = PixelFont.Create();
        var overlay = Sign with { Kind = StadiumObjectKind.Picture, Width = 2, Height = 1,
            Picture = new StadiumPicture(2, 1, new byte[] { 0, 3 }) };
        Sign.Draw(layer, font, _ => null, owners, 1);
        overlay.Draw(layer, font, _ => null, owners, 2);
        int start = Sign.Y * StadiumFile.StandWidth;
        Assert.Equal(1, owners[start]);
        Assert.Equal(2, owners[start + 1]);
    }

    [Fact]
    public void MalformedObjectsAreRejectedBeforeWrite()
    {
        var lib = new StadiumLibrary(_root.FullName);
        var file = new StadiumFile { Name = "Pitch" };
        foreach (var item in new[] { Sign with { X = -1 }, Sign with { Y = int.MaxValue }, Sign with { Width = 0 },
            Sign with { Height = 97 }, Sign with { Primary = 0 }, Sign with { Secondary = 65 },
            Sign with { Text = null! }, Sign with { Kind = (StadiumObjectKind)42 }, Sign with { Kind = StadiumObjectKind.Emblem } })
            Assert.Throws<InvalidDataException>(() => lib.Save(file with { Objects = [item] }));
        Assert.Throws<InvalidDataException>(() => lib.Save(file with { Objects = Enumerable.Repeat(Sign, StadiumFile.MaxObjects + 1).ToArray() }));
        Assert.Empty(lib.Designs);
    }

    [Fact]
    public void TransparencyAndOrderingKeepPaintUnderTheBadge()
    {
        var pixels = new byte[StadiumFile.StandWidth * StadiumFile.StandHeight];
        var font = PixelFont.Create();
        Sign.Draw(pixels, font, _ => null);
        int start = Sign.Y * StadiumFile.StandWidth;
        Assert.Equal(0, pixels[start - 1]);
        Assert.Equal(3, pixels[start]);
        Assert.Equal(2, pixels[start + StadiumFile.StandWidth + 1]);
        Assert.Contains((byte)3, pixels.AsSpan(start + 24 * StadiumFile.StandWidth + 1, 254).ToArray());
        var item = Sign with { Kind = StadiumObjectKind.Emblem, Team = "mod/foo", Width = 28, Height = 28 };
        var badge = new byte[T358SpriteImage.EmblemSize * T358SpriteImage.EmblemSize];
        badge[2] = 17;
        item.Draw(pixels, font, key => key == item.Team ? badge : null);
        Assert.Equal(3, pixels[start]);
        Assert.Equal(17, pixels[start + 1]);
        item.Draw(pixels, font, _ => null);
        Assert.Equal(17, pixels[start + 1]);
        Sign.Draw(pixels, font, _ => null);
        Assert.Equal(3, pixels[start + 1]);
    }

    [Theory]
    [InlineData(StadiumObjectKind.Fans)]
    [InlineData(StadiumObjectKind.Flag)]
    public void DecorationUsesBothColoursAndRespectsBounds(StadiumObjectKind kind)
    {
        var pixels = new byte[StadiumFile.StandWidth * StadiumFile.StandHeight];
        var item = Sign with { Kind = kind, X = 12, Y = 4, Width = 56, Height = 42 };
        item.Draw(pixels, PixelFont.Create(), _ => null);
        Assert.Contains(item.Primary, pixels);
        Assert.Contains(item.Secondary, pixels);
        for (int i = 0; i < pixels.Length; i++)
            if (pixels[i] != 0)
            {
                Assert.InRange(i % StadiumFile.StandWidth, 12, 67);
                Assert.InRange(i / StadiumFile.StandWidth, 4, 45);
            }
    }
}
