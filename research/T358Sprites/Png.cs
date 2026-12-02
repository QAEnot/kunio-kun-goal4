using System.IO.Compression;

namespace Kunio.Research.T358Sprites;

/// <summary>Minimal PNG writer: RGBA and grey + alpha.</summary>
public static class Png
{
    /// <summary>Palette values (0-255) through a 256-entry RGB table.</summary>
    public static void SaveRaw(byte[] values, int w, int h, byte[] rgb, string path)
    {
        var rgba = new byte[w * h * 4];
        for (int i = 0; i < w * h; i++)
        {
            int c = values[i];
            rgba[i * 4] = rgb[c * 3]; rgba[i * 4 + 1] = rgb[c * 3 + 1]; rgba[i * 4 + 2] = rgb[c * 3 + 2]; rgba[i * 4 + 3] = 255;
        }
        SaveRgba(rgba, w, h, path);
    }

    public static void SaveRgba(byte[] rgba, int w, int h, string path) => Save(rgba, w, h, 4, 6, path);

    /// <summary>Grey + alpha, two bytes per pixel.</summary>
    public static void SaveGreyAlpha(byte[] ga, int w, int h, string path) => Save(ga, w, h, 2, 4, path);

    private static void Save(byte[] pixels, int w, int h, int bpp, byte colourType, string path)
    {
        var raw = new byte[h * (w * bpp + 1)];
        for (int y = 0; y < h; y++) pixels.AsSpan(y * w * bpp, w * bpp).CopyTo(raw.AsSpan(y * (w * bpp + 1) + 1));
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Optimal, true)) z.Write(raw);
        using FileStream file = File.Create(path);
        file.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var hdr = new byte[13];
        WriteBe(hdr, 0, w); WriteBe(hdr, 4, h); hdr[8] = 8; hdr[9] = colourType;
        Chunk(file, "IHDR", hdr);
        Chunk(file, "IDAT", packed.ToArray());
        Chunk(file, "IEND", Array.Empty<byte>());
    }

    private static void WriteBe(byte[] b, int o, int v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        byte[] body = System.Text.Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
        uint crc = 0xFFFFFFFF;
        foreach (byte b in body) { crc ^= b; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1; }
        var len = new byte[4]; WriteBe(len, 0, data.Length);
        s.Write(len); s.Write(body);
        var c = new byte[4]; WriteBe(c, 0, (int)~crc); s.Write(c);
    }
}
