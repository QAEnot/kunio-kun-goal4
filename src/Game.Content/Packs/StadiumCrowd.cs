using System;
using System.Linq;

namespace Kunio.Game.Content.Packs;

public enum FanPose { Rest, Clap, Cheer, Jump, Scarf, LeanLeft, LeanRight, Dismay }

public sealed record FanFrame(FanPose Pose, int Ticks, StadiumPicture? Paint = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public StadiumPicture? Source { get; init; }
    internal bool Valid() => (Source == null || Source is { Width: 12, Height: 14 }) && Enum.IsDefined(Pose) && Ticks is >= 2 and <= 60 &&
        (Paint == null || Paint is { Width: 12, Height: 14 });
}

/// <summary>One sequence per reaction in order: idle, goal, miss, victory and loss.
/// Side 0 supports the hosts, side 1 the visitors. Frames are immutable.</summary>
public sealed record StadiumCrowd(int Side, bool Wave, FanFrame[][] Reactions)
{
    public const int Limit = 12;
    public bool Enabled { get; init; } = true;
    public static StadiumCrowd Default() => new(0, true,
    [
        [new(FanPose.Rest, 24), new(FanPose.Clap, 8), new(FanPose.Rest, 9), new(FanPose.Clap, 8)],
        [new(FanPose.Cheer, 6), new(FanPose.Jump, 8), new(FanPose.Cheer, 6), new(FanPose.Scarf, 14)],
        [new(FanPose.LeanLeft, 9), new(FanPose.Dismay, 22), new(FanPose.Rest, 16)],
        [new(FanPose.Scarf, 14), new(FanPose.LeanLeft, 8), new(FanPose.Jump, 8), new(FanPose.LeanRight, 8)],
        [new(FanPose.Rest, 14), new(FanPose.Dismay, 40), new(FanPose.LeanRight, 14)]
    ]);

    public StadiumCrowd Copy() => this with { Reactions = Reactions.Select(clip => clip.ToArray()).ToArray() };
    internal bool Valid() => Side is 0 or 1 && Reactions is { Length: 5 } &&
        Reactions.All(clip => clip is { Length: >= 1 and <= Limit } && clip.All(f => f != null && f.Valid()));
}

public sealed partial record StadiumObject
{
    public StadiumPicture FanSheet(int reaction)
    {
        if (Crowd == null || (uint)reaction >= 5 || !Crowd.Valid()) throw new ArgumentException("Invalid reaction");
        var clip = Crowd.Reactions[reaction];
        int width = clip.Length * 12;
        var pixels = new byte[width * 14];
        for (int i = 0; i < clip.Length; i++)
        {
            var sprite = FanPixels(clip[i]);
            for (int y = 0; y < 14; y++) Array.Copy(sprite, y * 12, pixels, y * width + i * 12, 12);
        }
        return new StadiumPicture(width, 14, pixels);
    }

    // One complete clip in row-major order. A transparent cell is invalid, so a failed import
    // cannot partially replace the selected reaction. Preserve timing for existing slots.
    public FanFrame[] ReadFanSheet(int reaction, StadiumPicture sheet)
    {
        if (Kind != StadiumObjectKind.Fans || Crowd == null || !Crowd.Valid() || (uint)reaction >= 5 ||
            sheet.Width % 12 != 0 || sheet.Height % 14 != 0 || sheet.Width * sheet.Height > StadiumCrowd.Limit * 168)
            throw new System.IO.InvalidDataException("Expected 1–12 frames of 12 × 14 pixels");
        var old = Crowd.Reactions[reaction];
        int columns = sheet.Width / 12;
        var frames = new FanFrame[columns * (sheet.Height / 14)];
        for (int i = 0; i < frames.Length; i++)
        {
            var pixels = new byte[168];
            int start = i / columns * 14 * sheet.Width + i % columns * 12;
            for (int y = 0; y < 14; y++)
                sheet.Pixels.Span.Slice(start + y * sheet.Width, 12).CopyTo(pixels.AsSpan(y * 12));
            frames[i] = new FanFrame(FanPose.Rest, i < old.Length ? old[i].Ticks : 8)
                { Source = new StadiumPicture(12, 14, pixels) };
        }
        return frames;
    }

    // One 12 x 14 supporter, then the same pose with the two shirt colours reversed.
    public byte[] FanPixels(FanFrame frame)
    {
        if (Kind != StadiumObjectKind.Fans || !frame.Valid()) throw new ArgumentException("Invalid fan frame");
        var data = new byte[336];
        if (frame.Source is { } source)
        {
            for (int i = 0; i < 168; i++)
            {
                byte ink = frame.Paint?.Pixels.Span[i] ?? 0;
                if (ink == 0) ink = source.Pixels.Span[i];
                data[i] = data[168 + i] = ink == 0 ? (byte)0x10 : ink;
            }
            return data;
        }
        var pose = frame.Pose;
        int dx = pose == FanPose.LeanLeft ? -1 : pose == FanPose.LeanRight ? 1 : 0;
        int top = pose switch { FanPose.Jump => 0, FanPose.Scarf => 4, FanPose.Dismay => 5, _ => 2 };
        for (int flip = 0; flip < 2; flip++)
        {
            byte a = flip == 0 ? Primary : Secondary, b = flip == 0 ? Secondary : Primary;
            const byte dark = 0x10, skin = 0x28, white = 0x31;
            void Dot(int x, int y, byte ink) => data[flip * 168 + y * 12 + x] = ink;
            for (int y = 0; y < 14; y++)
            for (int x = 0; x < 12; x++)
            {
                int u = x - dx, v = y - top;
                byte ink = dark;
                if (v >= 8 && v <= 12 && x >= 2 && x <= 9) ink = v == 8 || v == 11 ? b : a;
                if (v >= 0 && v < 8 && u >= 2 && u <= 9)
                {
                    if (v == 0 && u >= 3 && u <= 8) ink = a;
                    if (v == 1) ink = b;
                    if (v >= 2 && v <= 6 && u >= 3 && u <= 8) ink = skin;
                    if (v == 3 && (u == 4 || u == 7)) ink = dark;
                    if (v == 5 && (u == 5 || u == 6))
                        ink = pose is FanPose.Jump or FanPose.Cheer or FanPose.Scarf ? white : dark;
                }
                Dot(x, y, ink);
            }
            for (int side = 0; side < 2; side++)
            {
                void Arm(int x, int y, byte ink) => Dot(side == 0 ? x : 11 - x, y, ink);
                int start = pose switch
                {
                    FanPose.Cheer or FanPose.Jump or FanPose.Scarf => 1,
                    FanPose.LeanLeft when side == 0 => 2,
                    FanPose.LeanRight when side == 1 => 2,
                    _ => 9
                };
                for (int y = start; y <= Math.Min(13, top + 9); y++)
                    Arm(y < top + 6 ? 0 : 1, y, y < start + 2 ? skin : a);
                if (pose is FanPose.Clap or FanPose.Dismay)
                {
                    int y = pose == FanPose.Clap ? 10 : 8;
                    for (int x = 1; x <= 5; x++)
                    {
                        Arm(x, y, x < 4 ? a : skin);
                        Arm(x, y + 1, x < 4 ? a : skin);
                    }
                }
            }
            if (pose == FanPose.Scarf)
                for (int x = 0; x < 12; x++)
                {
                    Dot(x, 0, (x / 3 & 1) == 0 ? a : b);
                    Dot(x, 1, (x / 3 & 1) == 0 ? a : b);
                }
            if (frame.Paint is { } paint)
                for (int i = 0; i < 168; i++)
                    if (paint.Pixels.Span[i] != 0) data[flip * 168 + i] = paint.Pixels.Span[i];
        }
        return data;
    }
}
