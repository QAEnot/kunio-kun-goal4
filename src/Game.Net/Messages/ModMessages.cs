using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Kunio.Game.Net.Messages
{
    /// <summary>E7.w: one file of an offered mod: its path in the mod folder, size and SHA-256.</summary>
    public sealed class ModFile
    {
        public const int MaxPath = 96, MaxSize = 4 << 20;

        public ModFile(string path, int size, ReadOnlySpan<byte> sha256)
        {
            if (!ValidPath(path)) throw new ArgumentException($"Bad mod file path '{path}'.", nameof(path));
            Wire.Range(size, 0, MaxSize, nameof(size));
            Path = path;
            Size = size;
            _sha = Wire.CheckBytes(sha256, 32, nameof(sha256));
        }

        private readonly byte[] _sha;

        public string Path { get; }
        public int Size { get; }
        public ReadOnlySpan<byte> Sha256 => _sha;

        /// <summary>A relative path of lower-case ASCII segments (a-z, 0-9, '.', '_', '-') joined by '/', none of them "." or "..": a mod
        /// file can only land inside its own cache folder.</summary>
        public static bool ValidPath(string? path)
        {
            if (string.IsNullOrEmpty(path) || path!.Length > MaxPath) return false;
            foreach (string segment in path.Split('/'))
            {
                if (segment.Length == 0 || segment == "." || segment == "..") return false;
                if (segment.Any(c => !(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '.' || c == '_' || c == '-'))) return false;
            }
            return true;
        }

        internal void Write(ref SpanWriter w)
        {
            w.U8((byte)Path.Length);
            w.Bytes(Encoding.ASCII.GetBytes(Path));
            w.U32((uint)Size);
            w.Bytes(_sha);
        }

        internal static ModFile Read(ref SpanReader r)
        {
            string path = Encoding.ASCII.GetString(r.Bytes(r.U8()));
            uint size = r.U32();
            if (size > MaxSize) throw new FormatException("A mod file is too large.");
            return new ModFile(path, (int)size, r.Bytes(32));
        }
    }

    /// <summary>E7.w: an offered mod: id, version (as its manifest) and its files (manifest.json among them).</summary>
    public sealed class ModOffer
    {
        public const int MaxFiles = 255;

        public ModOffer(string id, string version, IReadOnlyList<ModFile> files)
        {
            Id = Wire.CheckString(id, nameof(id));
            Version = Wire.CheckString(version, nameof(version));
            if (Id.Length == 0 || !ModFile.ValidPath(Id) || Id.Contains('/')) throw new ArgumentException("Bad mod id.", nameof(id));
            if (!ValidVersion(Version)) throw new ArgumentException($"Bad mod version '{Version}'.", nameof(version));
            if (files is null || files.Count == 0 || files.Count > MaxFiles) throw new ArgumentException("1 to 255 files.", nameof(files));
            if (files.Select(f => f.Path).Distinct().Count() != files.Count) throw new ArgumentException("A file is listed twice.", nameof(files));
            if (!files.Any(f => f.Path == "manifest.json")) throw new ArgumentException("A mod has a manifest.json.", nameof(files));
            Id = id;
            Files = files.ToArray();
        }

        public string Id { get; }
        public string Version { get; }
        public IReadOnlyList<ModFile> Files { get; }

        /// <summary>The bytes of all files.</summary>
        public long Size => Files.Sum(f => (long)f.Size);

        /// <summary>E25.w: a version is one plain name segment (ASCII letters, digits, '.', '_', '+', '-'; 1..32 characters; not "." or
        /// ".."), since the client's cache folder of the mod is named after it: a server's version can never lead outside that cache.</summary>
        public static bool ValidVersion(string? version)
        {
            if (string.IsNullOrEmpty(version) || version!.Length > Wire.MaxStringBytes || version == "." || version == "..") return false;
            return version.All(c => c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '.' || c == '_' || c == '+' || c == '-');
        }
    }

    /// <summary>
    /// 0x16 S→C (E7.w, protocol 5): the mods of the server's content in load order (after its base pack, which is never offered):
    /// B count (0..16), count × (S id, S version, B file count, files × (B path length, path, U32 size, H32 SHA-256)). Sent after Welcome
    /// when the server has mods; a client whose gameplay hash differs downloads the missing files (<see cref="ModRequest"/>).
    /// </summary>
    public sealed class ModList : Message
    {
        public const int MaxMods = 16;

        public ModList(IReadOnlyList<ModOffer> mods)
        {
            if (mods is null || mods.Count > MaxMods) throw new ArgumentException("0 to 16 mods.", nameof(mods));
            if (mods.Select(m => m.Id).Distinct().Count() != mods.Count) throw new ArgumentException("A mod is listed twice.", nameof(mods));
            Mods = mods.ToArray();
        }

        public override MessageType Type => MessageType.ModList;
        public IReadOnlyList<ModOffer> Mods { get; }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U8((byte)Mods.Count);
            foreach (ModOffer m in Mods)
            {
                w.String(m.Id);
                w.String(m.Version);
                w.U8((byte)m.Files.Count);
                foreach (ModFile f in m.Files) f.Write(ref w);
            }
        }

        internal static ModList ReadBody(ref SpanReader r)
        {
            int count = r.U8();
            if (count > MaxMods) throw new FormatException("Too many mods.");
            var mods = new List<ModOffer>();
            for (int i = 0; i < count; i++)
            {
                string id = r.String(), version = r.String();
                int files = r.U8();
                var list = new List<ModFile>();
                for (int k = 0; k < files; k++) list.Add(ModFile.Read(ref r));
                mods.Add(new ModOffer(id, version, list));
            }
            return new ModList(mods);
        }
    }

    /// <summary>0x17 C→S (E7.w): B mod, B file (indices into the <see cref="ModList"/>), U32 offset: asks for the next chunk.</summary>
    public sealed class ModRequest : Message
    {
        public ModRequest(int mod, int file, int offset)
        {
            Wire.Range(mod, 0, ModList.MaxMods - 1, nameof(mod));
            Wire.Range(file, 0, ModOffer.MaxFiles - 1, nameof(file));
            Wire.Range(offset, 0, ModFile.MaxSize, nameof(offset));
            Mod = mod; File = file; Offset = offset;
        }

        public override MessageType Type => MessageType.ModRequest;
        public int Mod { get; }
        public int File { get; }
        public int Offset { get; }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U8((byte)Mod);
            w.U8((byte)File);
            w.U32((uint)Offset);
        }

        internal static ModRequest ReadBody(ref SpanReader r)
        {
            int mod = r.U8(), file = r.U8();
            uint offset = r.U32();
            if (offset > ModFile.MaxSize) throw new FormatException("Offset past a mod file's limit.");
            return new ModRequest(mod, file, (int)offset);
        }
    }

    /// <summary>0x18 S→C (E7.w): B mod, B file, U32 offset, U16 length (0..4096), the bytes: the answer to a <see cref="ModRequest"/>.</summary>
    public sealed class ModChunk : Message
    {
        public const int MaxData = 4096;
        private readonly byte[] _data;

        public ModChunk(int mod, int file, int offset, ReadOnlySpan<byte> data)
        {
            Wire.Range(mod, 0, ModList.MaxMods - 1, nameof(mod));
            Wire.Range(file, 0, ModOffer.MaxFiles - 1, nameof(file));
            Wire.Range(offset, 0, ModFile.MaxSize, nameof(offset));
            Wire.Range(data.Length, 0, MaxData, nameof(data));
            Mod = mod; File = file; Offset = offset;
            _data = data.ToArray();
        }

        public override MessageType Type => MessageType.ModChunk;
        public int Mod { get; }
        public int File { get; }
        public int Offset { get; }
        public ReadOnlySpan<byte> Data => _data;

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U8((byte)Mod);
            w.U8((byte)File);
            w.U32((uint)Offset);
            w.U16((ushort)_data.Length);
            w.Bytes(_data);
        }

        internal static ModChunk ReadBody(ref SpanReader r)
        {
            int mod = r.U8(), file = r.U8();
            uint offset = r.U32();
            if (offset > ModFile.MaxSize) throw new FormatException("Offset past a mod file's limit.");
            int length = r.U16();
            if (length > MaxData) throw new FormatException("A chunk is at most 4096 bytes.");
            return new ModChunk(mod, file, (int)offset, r.Bytes(length));
        }
    }
}
