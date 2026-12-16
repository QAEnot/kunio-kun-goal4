using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Mods
{
    /// <summary>
    /// E7.w: the server's side of the mod transfer (NETPLAY.md §5 "Mods"): the mods of its content in load order with their files in
    /// memory; answers a <see cref="ModRequest"/> with the next <see cref="ModChunk"/>.
    /// </summary>
    public sealed class ModOfferSet
    {
        private readonly List<IReadOnlyList<byte[]>> _bytes = new List<IReadOnlyList<byte[]>>();

        /// <param name="mods">Each mod's id, version and files (path in its folder, bytes), manifest.json among them.</param>
        public ModOfferSet(IEnumerable<(string Id, string Version, IReadOnlyList<(string Path, byte[] Bytes)> Files)> mods)
        {
            if (mods is null) throw new ArgumentNullException(nameof(mods));
            var offers = new List<ModOffer>();
            using var sha = SHA256.Create();
            foreach ((string id, string version, IReadOnlyList<(string Path, byte[] Bytes)> files) in mods)
            {
                offers.Add(new ModOffer(id, version, files.Select(f => new ModFile(f.Path, f.Bytes.Length, sha.ComputeHash(f.Bytes))).ToList()));
                _bytes.Add(files.Select(f => f.Bytes).ToList());
            }
            List = new ModList(offers);
        }

        public ModList List { get; }

        /// <summary>The chunk a request asks for, or null for a request outside the offer.</summary>
        public ModChunk? Chunk(ModRequest request)
        {
            if (request is null) throw new ArgumentNullException(nameof(request));
            if (request.Mod >= _bytes.Count || request.File >= _bytes[request.Mod].Count) return null;
            byte[] file = _bytes[request.Mod][request.File];
            if (request.Offset >= file.Length && !(file.Length == 0 && request.Offset == 0)) return null;
            int length = Math.Min(ModChunk.MaxData, file.Length - request.Offset);
            return new ModChunk(request.Mod, request.File, request.Offset, file.AsSpan(request.Offset, length));
        }
    }

    /// <summary>
    /// E7.w: the client's side of the mod transfer: each offered mod goes to its own cache folder <c>&lt;cache&gt;/&lt;id&gt;-&lt;version&gt;-&lt;hash&gt;</c>
    /// (the hash of the manifest file, so two servers' different mods with one id and version never mix); a file already there with the
    /// listed SHA-256 is kept, the others are asked for chunk by chunk, checked and written. <see cref="Folders"/> are then the mods to
    /// load after the base pack, in the server's order.
    /// </summary>
    public sealed class ModDownload
    {
        /// <summary>A server's mods are at most this large in all (64 MiB).</summary>
        public const long MaxTotal = 64L << 20;

        private readonly ModList _list;
        private readonly Action<ModRequest> _send;
        private readonly List<(int Mod, int File)> _todo = new List<(int, int)>();
        private readonly string _root;
        private MemoryStream? _buffer;

        public ModDownload(ModList list, string cacheDir, Action<ModRequest> send)
        {
            _list = list ?? throw new ArgumentNullException(nameof(list));
            if (string.IsNullOrEmpty(cacheDir)) throw new ArgumentException("A cache folder.", nameof(cacheDir));
            _send = send ?? throw new ArgumentNullException(nameof(send));
            _root = Path.GetFullPath(cacheDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            Folders = list.Mods.Select(m => Path.Combine(cacheDir,
                $"{m.Id}-{m.Version}-{Hex(m.Files.First(f => f.Path == "manifest.json").Sha256).Substring(0, 12)}")).ToList();
            Total = list.Mods.Sum(m => m.Size);
        }

        /// <summary>The mods' cache folders in the server's load order.</summary>
        public IReadOnlyList<string> Folders { get; }

        public long Total { get; }

        /// <summary>Bytes received in this download (files found in the cache not counted).</summary>
        public long Received { get; private set; }

        public bool Done { get; private set; }

        /// <summary>Why the download stopped, or null.</summary>
        public string? Error { get; private set; }

        /// <summary>Checks the cache and asks for the first missing file; <see cref="Done"/> at once when every file is there.</summary>
        public void Start()
        {
            if (Total > MaxTotal) { Fail($"the server's mods are {Total} bytes, more than {MaxTotal}"); return; }
            // E25.w: defence in depth (ids, versions and paths are already validated by the messages): nothing outside the cache.
            for (int m = 0; m < _list.Mods.Count; m++)
                for (int f = 0; f < _list.Mods[m].Files.Count; f++)
                    if (!Inside(FilePath(m, f))) { Fail($"{_list.Mods[m].Id}: {_list.Mods[m].Files[f].Path} would be outside the mod cache"); return; }
            for (int m = 0; m < _list.Mods.Count; m++)
                for (int f = 0; f < _list.Mods[m].Files.Count; f++)
                {
                    string path = FilePath(m, f);
                    if (!File.Exists(path) || !Same(File.ReadAllBytes(path), _list.Mods[m].Files[f].Sha256)) _todo.Add((m, f));
                }
            Next();
        }

        /// <summary>A chunk from the server: appended when it is the one asked for; a finished file is checked and written.</summary>
        public void OnChunk(ModChunk chunk)
        {
            if (chunk is null) throw new ArgumentNullException(nameof(chunk));
            if (Done || Error != null || _todo.Count == 0 || _buffer == null) return;
            (int m, int f) = _todo[0];
            if (chunk.Mod != m || chunk.File != f || chunk.Offset != _buffer.Length) return;    // a stale or repeated answer
            ModFile file = _list.Mods[m].Files[f];
            if (_buffer.Length + chunk.Data.Length > file.Size || chunk.Data.Length == 0 && file.Size > 0) { Fail($"{file.Path}: bad chunk"); return; }
            _buffer.Write(chunk.Data.ToArray(), 0, chunk.Data.Length);
            Received += chunk.Data.Length;
            if (_buffer.Length < file.Size) { _send(new ModRequest(m, f, (int)_buffer.Length)); return; }
            byte[] bytes = _buffer.ToArray();
            if (!Same(bytes, file.Sha256)) { Fail($"{file.Path}: SHA-256 differs from the list"); return; }
            string path = FilePath(m, f);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
            _todo.RemoveAt(0);
            Next();
        }

        private void Next()
        {
            if (_todo.Count == 0) { _buffer = null; Done = true; return; }
            _buffer = new MemoryStream();
            if (_list.Mods[_todo[0].Mod].Files[_todo[0].File].Size == 0)
            {
                // An empty file: nothing to ask for.
                string path = FilePath(_todo[0].Mod, _todo[0].File);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, Array.Empty<byte>());
                _todo.RemoveAt(0);
                Next();
                return;
            }
            _send(new ModRequest(_todo[0].Mod, _todo[0].File, 0));
        }

        private void Fail(string why)
        {
            Error = why;
            _todo.Clear();
            _buffer = null;
        }

        private string FilePath(int m, int f) =>
            Path.Combine(Folders[m], _list.Mods[m].Files[f].Path.Replace('/', Path.DirectorySeparatorChar));

        private bool Inside(string path) =>
            Path.GetFullPath(path).StartsWith(_root, Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

        private static bool Same(byte[] bytes, ReadOnlySpan<byte> sha256)
        {
            using var sha = SHA256.Create();
            return sha.ComputeHash(bytes).AsSpan().SequenceEqual(sha256);
        }

        private static string Hex(ReadOnlySpan<byte> bytes) => string.Concat(bytes.ToArray().Select(b => b.ToString("x2")));
    }
}
