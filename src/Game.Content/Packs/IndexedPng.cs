using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;

namespace Kunio.Game.Content.Packs
{
    /// <summary>
    /// A minimal reader of indexed PNG images (colour type 3, bit depth 1, 2, 4 or 8, no interlace) for sprite sheets (E16.b):
    /// the pixel indices and the PLTE colours. CRCs are not checked (the manifest's SHA-256 covers the file).
    /// </summary>
    public sealed class IndexedPng
    {
        public const int MaxSide = 2048;
        private static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private IndexedPng(int width, int height, byte[] pixels, byte[] palette)
        {
            Width = width; Height = height; Pixels = pixels; Palette = palette;
        }

        public int Width { get; }
        public int Height { get; }

        /// <summary>One palette index per pixel, row by row.</summary>
        public byte[] Pixels { get; }

        /// <summary>The PLTE entries, 3 bytes RGB each.</summary>
        public byte[] Palette { get; }

        /// <summary>Decodes <paramref name="png"/>; a malformed or unsupported image throws <see cref="InvalidDataException"/>.</summary>
        public static IndexedPng Decode(byte[] png) => Decode(png, MaxSide);

        /// <summary>E7.u: <see cref="Decode(byte[])"/> with another side limit (the team art template is 4672 px high).</summary>
        public static IndexedPng Decode(byte[] png, int maxSide)
        {
            if (png is null) throw new ArgumentNullException(nameof(png));
            if (png.Length < 8 || !png.AsSpan(0, 8).SequenceEqual(Signature)) throw new InvalidDataException("not a PNG file");
            int width = 0, height = 0, depth = 0;
            byte[]? palette = null;
            using var data = new MemoryStream();
            bool header = false, end = false;
            int at = 8;
            while (at + 12 <= png.Length && !end)
            {
                int length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at));
                if (length < 0 || at + 12 + (long)length > png.Length) throw new InvalidDataException("truncated chunk");
                string type = System.Text.Encoding.ASCII.GetString(png, at + 4, 4);
                ReadOnlySpan<byte> body = png.AsSpan(at + 8, length);
                switch (type)
                {
                    case "IHDR":
                        if (length != 13) throw new InvalidDataException("bad IHDR");
                        width = BinaryPrimitives.ReadInt32BigEndian(body);
                        height = BinaryPrimitives.ReadInt32BigEndian(body.Slice(4));
                        depth = body[8];
                        if (body[9] != 3) throw new InvalidDataException("the image must be indexed (PNG colour type 3)");
                        if (depth != 1 && depth != 2 && depth != 4 && depth != 8) throw new InvalidDataException("bit depth must be 1, 2, 4 or 8");
                        if (body[10] != 0 || body[11] != 0) throw new InvalidDataException("unknown compression or filter method");
                        if (body[12] != 0) throw new InvalidDataException("interlaced images are not supported");
                        if (width < 1 || height < 1 || width > maxSide || height > maxSide) throw new InvalidDataException($"the image must be 1..{maxSide} px on each side");
                        header = true;
                        break;
                    case "PLTE":
                        if (length % 3 != 0 || length > 768) throw new InvalidDataException("bad PLTE");
                        palette = body.ToArray();
                        break;
                    case "IDAT":
                        if (!header) throw new InvalidDataException("IDAT before IHDR");
                        data.Write(body);
                        break;
                    case "IEND":
                        end = true;
                        break;
                }
                at += 12 + length;
            }
            if (!header || !end) throw new InvalidDataException("missing IHDR or IEND");
            if (palette == null) throw new InvalidDataException("an indexed PNG needs a PLTE chunk");

            int stride = (width * depth + 7) / 8;
            var raw = new byte[(stride + 1) * height];
            data.Position = 0;
            try
            {
                using var z = new ZLibStream(data, CompressionMode.Decompress);
                int read = 0;
                while (read < raw.Length)
                {
                    int n = z.Read(raw, read, raw.Length - read);
                    if (n == 0) throw new InvalidDataException("image data too short");
                    read += n;
                }
            }
            catch (InvalidDataException) { throw; }
            catch (Exception e) when (e is IOException) { throw new InvalidDataException($"bad image data: {e.Message}"); }

            var pixels = new byte[width * height];
            var previous = new byte[stride];
            var line = new byte[stride];
            int bpp = Math.Max(1, depth / 8);
            for (int y = 0; y < height; y++)
            {
                int filter = raw[y * (stride + 1)];
                Array.Copy(raw, y * (stride + 1) + 1, line, 0, stride);
                for (int i = 0; i < stride; i++)
                {
                    int a = i >= bpp ? line[i - bpp] : 0, b = previous[i], c = i >= bpp ? previous[i - bpp] : 0;
                    line[i] = filter switch
                    {
                        0 => line[i],
                        1 => (byte)(line[i] + a),
                        2 => (byte)(line[i] + b),
                        3 => (byte)(line[i] + ((a + b) >> 1)),
                        4 => (byte)(line[i] + Paeth(a, b, c)),
                        _ => throw new InvalidDataException($"unknown row filter {filter}"),
                    };
                }
                for (int x = 0; x < width; x++)
                {
                    int bit = x * depth;
                    int value = depth == 8 ? line[x] : (line[bit >> 3] >> (8 - depth - (bit & 7))) & ((1 << depth) - 1);
                    pixels[y * width + x] = (byte)value;
                }
                (previous, line) = (line, previous);
            }
            return new IndexedPng(width, height, pixels, palette);
        }

        private static int Paeth(int a, int b, int c)
        {
            int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }

        /// <summary>Encodes an indexed PNG with bit depth <paramref name="depth"/> (1, 2, 4 or 8) and row filter <paramref name="filter"/>
        /// (0-4) on every row: for tests and tools.</summary>
        public static byte[] Encode(int width, int height, ReadOnlySpan<byte> pixels, ReadOnlySpan<byte> palette, int depth = 8, int filter = 0)
        {
            if (pixels.Length != width * height) throw new ArgumentException("one index per pixel", nameof(pixels));
            if (depth != 1 && depth != 2 && depth != 4 && depth != 8) throw new ArgumentOutOfRangeException(nameof(depth));
            if (filter < 0 || filter > 4) throw new ArgumentOutOfRangeException(nameof(filter));
            using var output = new MemoryStream();
            output.Write(Signature);
            var ihdr = new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(ihdr, width);
            BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), height);
            ihdr[8] = (byte)depth; ihdr[9] = 3;
            Chunk(output, "IHDR", ihdr);
            Chunk(output, "PLTE", palette.ToArray());
            int stride = (width * depth + 7) / 8;
            var previous = new byte[stride];
            var line = new byte[stride];
            var filtered = new byte[stride];
            using (var zdata = new MemoryStream())
            {
                using (var z = new ZLibStream(zdata, CompressionLevel.Optimal, true))
                {
                    for (int y = 0; y < height; y++)
                    {
                        Array.Clear(line, 0, stride);
                        for (int x = 0; x < width; x++)
                        {
                            int v = pixels[y * width + x];
                            if (v >= 1 << depth) throw new ArgumentException($"index {v} does not fit {depth} bits", nameof(pixels));
                            int bit = x * depth;
                            line[bit >> 3] |= (byte)(v << (8 - depth - (bit & 7)));
                        }
                        for (int i = 0; i < stride; i++)
                        {
                            int a = i >= 1 ? line[i - 1] : 0, b = previous[i], c = i >= 1 ? previous[i - 1] : 0;
                            filtered[i] = filter switch
                            {
                                1 => (byte)(line[i] - a),
                                2 => (byte)(line[i] - b),
                                3 => (byte)(line[i] - ((a + b) >> 1)),
                                4 => (byte)(line[i] - Paeth(a, b, c)),
                                _ => line[i],
                            };
                        }
                        z.WriteByte((byte)filter);
                        z.Write(filtered, 0, stride);
                        Array.Copy(line, previous, stride);
                    }
                }
                Chunk(output, "IDAT", zdata.ToArray());
            }
            Chunk(output, "IEND", Array.Empty<byte>());
            return output.ToArray();
        }

        private static void Chunk(Stream output, string type, byte[] body)
        {
            Span<byte> word = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(word, body.Length);
            output.Write(word);
            byte[] name = System.Text.Encoding.ASCII.GetBytes(type);
            output.Write(name);
            output.Write(body);
            uint crc = Crc(name, body);
            BinaryPrimitives.WriteUInt32BigEndian(word, crc);
            output.Write(word);
        }

        private static uint Crc(byte[] name, byte[] body)
        {
            uint c = 0xFFFFFFFF;
            foreach (byte b in name) c = Step(c, b);
            foreach (byte b in body) c = Step(c, b);
            return c ^ 0xFFFFFFFF;
        }

        private static uint Step(uint c, byte b)
        {
            c ^= b;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            return c;
        }
    }
}
