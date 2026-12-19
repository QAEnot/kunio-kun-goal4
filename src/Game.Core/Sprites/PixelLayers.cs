using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Core.Sprites
{
    /// <summary>One bottom-to-top stack of indexed paint layers. Slot zero is transparent.</summary>
    public sealed class PixelLayers
    {
        public const int Limit = 8, FrameSize = SkillPhase.Width * SkillPhase.Height;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        // Optional private body or the original pixels of a skill frame. Emblems keep their existing base.
        public byte[]? Base { get; set; }
        public List<PixelLayer> Layers { get; } = new List<PixelLayer>();
        public bool Empty => Base == null && Layers.Count == 0;

        public void Overlay(Span<byte> destination)
        {
            foreach (var layer in Layers)
                if (layer.Visible) layer.PaintOver(destination);
        }

        public byte[] Flatten()
        {
            var result = (byte[])(Base ?? throw new InvalidOperationException("Missing frame base.")).Clone();
            Overlay(result);
            return result;
        }

        // Fixed dimensions come from the target. Each byte stores two palette indices.
        internal void Write(Stream stream, int size)
        {
            if (Layers.Count > Limit) throw new FormatException("Too many layers.");
            void Pixels(byte[] pixels)
            {
                if (pixels.Length != size) throw new FormatException("Wrong layer dimensions.");
                for (int i = 0; i < size; i += 2)
                {
                    if ((pixels[i] | pixels[i + 1]) > 15) throw new FormatException("Invalid layer colour.");
                    stream.WriteByte((byte)(pixels[i] | pixels[i + 1] << 4));
                }
            }
            stream.WriteByte((byte)(Layers.Count | (Base == null ? 0 : 128)));
            if (Base != null) Pixels(Base);
            foreach (var layer in Layers)
            {
                var name = Utf8.GetBytes(layer.Name);
                if (name.Length > 96 || layer.Name.Any(char.IsControl)) throw new FormatException("Invalid layer name.");
                stream.WriteByte((byte)(name.Length | (layer.Visible ? 128 : 0)));
                stream.Write(name);
                Pixels(layer.Pixels);
            }
        }

        private static ReadOnlySpan<byte> Take(ref ReadOnlySpan<byte> file, int length)
        {
            if (file.Length < length) throw new FormatException("Truncated paint layers.");
            var block = file.Slice(0, length);
            file = file.Slice(length);
            return block;
        }

        private static byte[] ReadPixels(ref ReadOnlySpan<byte> file, int size)
        {
            var packed = Take(ref file, size / 2);
            var pixels = new byte[size];
            for (int i = 0; i < packed.Length; i++)
            {
                pixels[i * 2] = (byte)(packed[i] & 15);
                pixels[i * 2 + 1] = (byte)(packed[i] >> 4);
            }
            return pixels;
        }

        internal static PixelLayers Read(ref ReadOnlySpan<byte> file, int size)
        {
            var stack = new PixelLayers();
            int flags = Take(ref file, 1)[0], count = flags & 127;
            if (count > Limit) throw new FormatException("Too many layers.");
            if ((flags & 128) != 0) stack.Base = ReadPixels(ref file, size);
            for (int i = 0; i < count; i++)
            {
                int header = Take(ref file, 1)[0], length = header & 127;
                if (length > 96) throw new FormatException("Invalid layer name length.");
                string name;
                try { name = Utf8.GetString(Take(ref file, length)); }
                catch (DecoderFallbackException e) { throw new FormatException("Invalid layer name.", e); }
                if (name.Any(char.IsControl)) throw new FormatException("Invalid layer name.");
                stack.Layers.Add(new PixelLayer(name, ReadPixels(ref file, size)) { Visible = (header & 128) != 0 });
            }
            return stack;
        }

        public byte[] EncodeFrame()
        {
            if (Base == null) throw new FormatException("Missing frame base.");
            using var buffer = new MemoryStream();
            Write(buffer, FrameSize);
            return buffer.ToArray();
        }

        public static PixelLayers DecodeFrame(ReadOnlySpan<byte> file)
        {
            var result = Read(ref file, FrameSize);
            if (!file.IsEmpty || result.Base == null) throw new FormatException("Invalid frame layers.");
            return result;
        }
    }

    public sealed class PixelLayer
    {
        public string Name { get; set; }
        public byte[] Pixels { get; }
        public bool Visible { get; set; } = true;

        public PixelLayer(string name, byte[] pixels) { Name = name; Pixels = pixels; }

        public void PaintOver(Span<byte> destination)
        {
            for (int i = 0; i < Pixels.Length; i++)
                if (Pixels[i] != 0) destination[i] = Pixels[i];
        }
    }
}
